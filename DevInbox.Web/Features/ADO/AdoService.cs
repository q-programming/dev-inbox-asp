using DevInbox.Web.Common.Utils;
using System.Text.Json;
using DevInbox.Web.Features.ADO.Client;
using DevInbox.Web.Features.ADO.Client.DTO;
using DevInbox.Web.Features.ADO.Config;
using DevInbox.Web.Features.ADO.Domain;
using DevInbox.Web.Features.Inbox.Domain;
using DevInbox.Web.Features.Sync.Domain;
using DevInbox.Web.Infrastructure.OpenApi.Generated;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using InboxReason = DevInbox.Web.Features.Inbox.Domain.InboxReason;
using ItemSource = DevInbox.Web.Features.Inbox.Domain.ItemSource;
using ItemType = DevInbox.Web.Features.Inbox.Domain.ItemType;
using GeneratedItemType = DevInbox.Web.Infrastructure.OpenApi.Generated.ItemType;

namespace DevInbox.Web.Features.ADO;

public class AdoService(
    IAdoProfileRepository repository,
    IInboxItemRepository inboxItemRepository,
    IAdoClient adoClient,
    IOptions<AdoOptions> options,
    IMemoryCache cache,
    ILogger<AdoService> logger) : IService, IAdoService
{
    private static readonly TimeSpan StateCategoriesCacheTtl = TimeSpan.FromHours(6);

    /// <summary>State categories (Azure DevOps' process-independent grouping) that mean the item is finished.</summary>
    private static readonly string[] ClosedStateCategories = ["Completed", "Removed", "Resolved"];

    /// <summary>
    /// How long the cached project list (<see cref="AdoProfile.ProjectsJson"/>) is trusted before a
    /// normal sync re-discovers it — bounds the "a project was added/removed" staleness window
    /// without paying the discovery call (<c>GET _apis/projects</c>) on every single sync.
    /// </summary>
    private static readonly TimeSpan ProjectsCacheTtl = TimeSpan.FromHours(24);

    /// <summary>Work item states treated as "done" across the common ADO process templates (Agile, Scrum, Basic, CMMI) — process-specific states beyond these aren't distinguishable via a single shared WIQL query.</summary>
    private static readonly string[] ClosedWorkItemStates = ["Closed", "Resolved", "Removed", "Done"];

    public async Task<AdoWorkItemDetail> GetDetailsAsync(InboxItem item, CancellationToken ct)
    {
        if (item.ExternalId is null || item.Scope is null)
        {
            throw new InvalidOperationException($"Inbox item {item.Id} has no ADO organization/project reference to look up.");
        }

        // Both work item and PR Repository encodings start with "{organization}/..." — see
        // BuildWorkItemScope/BuildPrRepository — so the organization can be extracted before
        // knowing which shape the rest of the string has.
        var organization = item.Scope.Split('/', 2)[0];

        // item.InboxId doubles as the owning user's id (Inbox's key is the user's own id).
        var profile = await repository.GetByUserIdAndOrganizationAsync(item.InboxId, organization)
            ?? throw new InvalidOperationException($"No ADO profile found for user {item.InboxId} and organization '{organization}'.");

        var accessToken = profile.AccessToken
            ?? throw new InvalidOperationException($"No stored access token for ADO profile {profile.AdoLogin}.");

        try
        {
            return item.Type == ItemType.PR
                ? await GetPullRequestDetailsAsync(accessToken, item, ct)
                : await GetWorkItemDetailsAsync(accessToken, item, ct);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // The work item/PR/project no longer exists on the ADO side (deleted, project removed,// permissions revoked, ...) 
            logger.LogInformation(
                "[ADO] Item {ItemId} (external id {ExternalId}) no longer exists on Azure DevOps — removing stale inbox item",
                item.Id, item.ExternalId);
            await inboxItemRepository.DeleteAsync(item);
            throw new NotFoundException($"ADO item {item.ExternalId} no longer exists and has been removed from your inbox.");
        }
        catch (Exception ex) when (IsAuthRejected(ex))
        {
            await MarkInvalidAsync(profile, ex);
            throw new ForbiddenException(
                $"Azure DevOps rejected the stored token for organization '{organization}' — reconnect it with the required scopes.");
        }
    }

    private async Task<AdoWorkItemDetail> GetWorkItemDetailsAsync(string accessToken, InboxItem item, CancellationToken ct)
    {
        // Work items are scoped "{organization}/{project}[/{team}]" — see BuildWorkItemScope.
        var parts = item.Scope!.Split('/', 3);
        if (parts.Length < 2)
        {
            throw new InvalidOperationException($"Inbox item {item.Id} has a malformed ADO project reference '{item.Scope}' — expected \"organization/project[/team]\".");
        }
        var (organization, project) = (parts[0], parts[1]);

        if (!int.TryParse(item.ExternalId, out var workItemId))
        {
            throw new InvalidOperationException($"Inbox item {item.Id} has a non-numeric ADO work item id '{item.ExternalId}'.");
        }

        var workItem = await adoClient.GetWorkItemDetailAsync(accessToken, organization, workItemId, ct);
        var comments = await adoClient.GetWorkItemCommentsAsync(accessToken, organization, project, workItemId, ct);
        var linkedWorkItems = await ResolveLinkedWorkItemsAsync(accessToken, organization, project, workItem, ct);
        var parent = linkedWorkItems.FirstOrDefault(l => l.Relation == AdoLinkRelation.Parent);
        return new AdoWorkItemDetail
        {
            WorkItemId = workItem.Id.ToString(),
            Organization = organization,
            Project = workItem.Fields.TeamProject ?? project,
            Title = workItem.Fields.Title ?? string.Empty,
            WorkItemType = workItem.Fields.WorkItemType ?? string.Empty,
            State = workItem.Fields.State ?? string.Empty,
            Description = workItem.Fields.Description ?? string.Empty,
            DescriptionFormat = ContentFormatDetector.Detect(workItem.Fields.Description),
            AcceptanceCriteria = workItem.Fields.AcceptanceCriteria,
            AcceptanceCriteriaFormat = ContentFormatDetector.Detect(workItem.Fields.AcceptanceCriteria),
            ReproSteps = workItem.Fields.ReproSteps,
            ReproStepsFormat = ContentFormatDetector.Detect(workItem.Fields.ReproSteps),
            Area = workItem.Fields.AreaPath ?? string.Empty,
            AssignedTo = MapPerson(workItem.Fields.AssignedTo),
            CreatedAt = workItem.Fields.CreatedDate ?? DateTimeOffset.UtcNow,
            UpdatedAt = workItem.Fields.ChangedDate ?? DateTimeOffset.UtcNow,
            Url = $"https://dev.azure.com/{organization}/{Uri.EscapeDataString(project)}/_workitems/edit/{workItem.Id}",
            Tags = SplitTags(workItem.Fields.Tags),
            Parent = parent is null ? null : new LinkedItem { Id = parent.Id, Title = parent.Title, Type = "WorkItem", Url = parent.Url },
            LinkedWorkItems = linkedWorkItems,
            Comments = [.. comments
                .OrderByDescending(c => c.CreatedDate)
                .Select(c => new CommentPreview
                {
                    Author = MapPerson(c.CreatedBy),
                    Body = c.Text ?? string.Empty,
                    BodyFormat = ContentFormatDetector.Detect(c.Text),
                    CreatedAt = c.CreatedDate
                })]
        };
    }

    private async Task<AdoWorkItemDetail> GetPullRequestDetailsAsync(string accessToken, InboxItem item, CancellationToken ct)
    {
        // Pull requests are keyed "{organization}/{project}/{repository}" — see BuildPrRepository.
        var parts = item.Scope!.Split('/', 3);
        if (parts.Length != 3)
        {
            throw new InvalidOperationException($"Inbox item {item.Id} has a malformed ADO repository reference '{item.Scope}' — expected \"organization/project/repository\".");
        }
        var (organization, project, repositoryName) = (parts[0], parts[1], parts[2]);

        if (!int.TryParse(item.ExternalId, out var pullRequestId))
        {
            throw new InvalidOperationException($"Inbox item {item.Id} has a non-numeric ADO pull request id '{item.ExternalId}'.");
        }

        var pr = await adoClient.GetPullRequestDetailAsync(accessToken, organization, project, repositoryName, pullRequestId, ct);
        var threads = await adoClient.GetPullRequestThreadsAsync(accessToken, organization, project, repositoryName, pullRequestId, ct);

        // System-generated status threads (votes cast, commits pushed, etc.) have commentType
        // "system" rather than "text" — filtered out so only human-authored comments surface.
        var comments = threads
            .SelectMany(t => t.Comments)
            .Where(c => string.Equals(c.CommentType, "text", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(c.Content))
            .OrderByDescending(c => c.PublishedDate)
            .Select(c => new CommentPreview
            {
                Author = MapPerson(c.Author),
                Body = c.Content ?? string.Empty,
                BodyFormat = ContentFormatDetector.Detect(c.Content),
                CreatedAt = c.PublishedDate
            })
            .ToList();

        return new AdoWorkItemDetail
        {
            WorkItemId = pr.PullRequestId.ToString(),
            Project = project,
            Title = pr.Title,
            WorkItemType = "Pull Request",
            State = pr.Status,
            Description = pr.Description ?? string.Empty,
            DescriptionFormat = ContentFormatDetector.Detect(pr.Description),
            Area = repositoryName,
            AssignedTo = MapPerson(pr.CreatedBy),
            CreatedAt = pr.CreationDate,
            UpdatedAt = pr.ClosedDate ?? pr.CreationDate,
            Url = $"https://dev.azure.com/{organization}/{Uri.EscapeDataString(project)}/_git/{Uri.EscapeDataString(repositoryName)}/pullrequest/{pullRequestId}",
            Tags = [],
            Comments = comments
        };
    }

    private static PersonReference? MapPerson(AdoIdentityRefDTO? identity) =>
        identity is null ? null : new PersonReference { DisplayName = identity.DisplayName, Login = identity.UniqueName };

    private static List<string> SplitTags(string? tags) =>
        string.IsNullOrWhiteSpace(tags)
            ? []
            : [.. tags.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    /// <summary>
    /// Maps parent/child/related work item relations, then hydrates id → title/type/state with a
    /// single batch call (relations only carry REST urls). Falls back to bare ids if that call
    /// fails for a non-auth reason, so a hiccup never blanks the whole detail view.
    /// </summary>
    private async Task<List<AdoLinkedWorkItem>> ResolveLinkedWorkItemsAsync(
        string accessToken, string organization, string project, AdoWorkItemDTO workItem, CancellationToken ct)
    {
        var linked = (workItem.Relations ?? [])
            .Select(r => (Relation: MapRelationKind(r.Rel, r.Url), Id: ExtractWorkItemId(r.Url)))
            .Where(r => r.Relation is not null && r.Id is not null)
            .Select(r => (Relation: r.Relation!.Value, Id: r.Id!.Value))
            .DistinctBy(r => (r.Relation, r.Id))
            .ToList();
        if (linked.Count == 0)
        {
            return [];
        }

        var details = new Dictionary<int, AdoWorkItemDTO>();
        try
        {
            var fetched = await adoClient.GetWorkItemsBatchAsync(accessToken, organization, project, [.. linked.Select(l => l.Id).Distinct()], ct);
            foreach (var item in fetched ?? [])
            {
                details[item.Id] = item;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !IsAuthRejected(ex))
        {
            logger.LogDebug(ex, "[ADO] Could not resolve linked work items of {WorkItemId}; showing ids only", workItem.Id);
        }

        return [.. linked
            .OrderBy(l => l.Relation)
            .Select(l =>
            {
                details.TryGetValue(l.Id, out var linkedItem);
                var linkedProject = linkedItem?.Fields.TeamProject ?? project;
                return new AdoLinkedWorkItem
                {
                    Id = l.Id.ToString(),
                    Title = linkedItem?.Fields.Title ?? $"Work item {l.Id}",
                    Type = linkedItem?.Fields.WorkItemType ?? string.Empty,
                    ItemType = Enum.Parse<GeneratedItemType>(MapWorkItemType(linkedItem?.Fields.WorkItemType).ToString()),
                    State = linkedItem?.Fields.State ?? string.Empty,
                    Url = $"https://dev.azure.com/{organization}/{Uri.EscapeDataString(linkedProject)}/_workitems/edit/{l.Id}",
                    Relation = l.Relation
                };
            })];
    }

    private static AdoLinkRelation? MapRelationKind(string rel, string url) => rel switch
    {
        "System.LinkTypes.Hierarchy-Reverse" => AdoLinkRelation.Parent,
        "System.LinkTypes.Hierarchy-Forward" => AdoLinkRelation.Child,
        "System.LinkTypes.Related" => AdoLinkRelation.Related,
        // Duplicate, dependency, tested-by... — any other link to a work item in the same organization.
        // Remote links point to another organization, so their ids would not resolve here.
        _ when !rel.Contains(".Remote.", StringComparison.Ordinal)
               && url.Contains("/_apis/wit/workItems/", StringComparison.OrdinalIgnoreCase) => AdoLinkRelation.Other,
        _ => null
    };

    private static int? ExtractWorkItemId(string url) =>
        int.TryParse(url.Split('/').LastOrDefault(), out var id) ? id : null;

    public async Task<IReadOnlyList<InboxItemChange>> SyncWorkItemsAsync(
        long userId,
        DateTimeOffset? updatedSince = null,
        bool forceFullSync = false,
        CancellationToken ct = default)
    {
        // Each profile is a distinct organization+PAT pair — sync every connected organization
        // independently so one org's failure (invalid PAT, unauthorized, etc.) doesn't block the
        // others.
        var profiles = await repository.GetAllByUserIdAsync(userId);
        if (profiles.Count == 0)
        {
            logger.LogWarning("No ADO profile found for user {UserId}", userId);
            return [];
        }

        var changedItems = new List<InboxItemChange>();
        var failures = new List<string>();
        foreach (var profile in profiles)
        {
            try
            {
                var profileChanges = await SyncProfileAsync(profile, updatedSince, forceFullSync, ct);
                changedItems.AddRange(profileChanges);
                await RecordSyncAsync(profile, profileChanges, null);
            }
            catch (IntegrationSyncException ex)
            {
                changedItems.AddRange(ex.PartialItems);
                failures.Add(ex.Message);
                await RecordSyncAsync(profile, ex.PartialItems.ToList(), ex.Message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "[ADO] Sync failed for organization {Organization}", profile.Organization);
                var message = $"Organization '{profile.Organization}': sync failed ({ex.GetType().Name}).";
                failures.Add(message);
                await RecordSyncAsync(profile, [], message);
            }
        }

        // One organization failing must not hide the others' results, but the caller still has to
        // know the sync was incomplete (it keeps its checkpoint where it was).
        if (failures.Count > 0)
        {
            throw new IntegrationSyncException(string.Join(" ", failures), changedItems);
        }

        return changedItems;
    }

    private async Task RecordSyncAsync(AdoProfile profile, IReadOnlyCollection<InboxItemChange> changes, string? error)
    {
        profile.RecordSync(changes, error);
        await repository.UpdateAsync(profile);
    }

    private async Task<IReadOnlyList<InboxItemChange>> SyncProfileAsync(
        AdoProfile profile,
        DateTimeOffset? updatedSince,
        bool forceFullSync,
        CancellationToken ct)
    {
        if (profile.Status != Sync.Domain.IntegrationStatus.Active)
        {
            logger.LogWarning("ADO profile for user {UserId}/organization {Organization} is not active (status: {Status})", profile.UserId, profile.Organization, profile.Status);
            throw new IntegrationSyncException(
                $"Organization '{profile.Organization}' is {profile.Status} — reconnect it in Settings.");
        }

        var accessToken = profile.AccessToken
            ?? throw new InvalidOperationException($"No stored access token for ADO profile {profile.AdoLogin}.");

        // A first-ever sync (updatedSince is null) has no incremental checkpoint to filter by, so
        // it's treated the same as a forced full sync for the purposes of scoping the WIQL query.
        var isInitialSync = updatedSince is null || forceFullSync;

        logger.LogDebug(
            "[ADO] Starting {SyncKind} sync for {AdoLogin} (organization {Organization})",
            isInitialSync ? "initial/full" : $"incremental (since {updatedSince:O})", profile.AdoLogin, profile.Organization);

        IReadOnlyList<AdoProjectRef> projects;
        try
        {
            projects = await ResolveProjectsAsync(profile, accessToken, forceFullSync, ct);
        }
        catch (Exception ex) when (IsUnauthorized(ex))
        {
            await MarkInvalidAsync(profile, ex);
            throw new IntegrationSyncException(
                $"Organization '{profile.Organization}': token rejected (401) — reconnect it in Settings.", innerException: ex);
        }

        if (projects.Count == 0)
        {
            logger.LogDebug("[ADO] No accessible projects for {AdoLogin} (organization {Organization}) — nothing to sync", profile.AdoLogin, profile.Organization);
            return [];
        }

        var changedItems = new List<InboxItemChange>();
        try
        {
            var results = await Task.WhenAll(projects.Select(project => SyncProjectAsync(profile, accessToken, project, updatedSince, isInitialSync, ct)));

            var workItems = results.SelectMany(r => r.WorkItems).ToList();
            var pullRequests = results.SelectMany(r => r.PullRequests).ToList();
            var staleProjectCount = results.Count(r => r.ProjectIsStale);
            var forbiddenProjects = results.Where(r => r.ForbiddenProject is not null).Select(r => r.ForbiddenProject!).ToList();

            logger.LogDebug(
                "[ADO] Fetched {WorkItemCount} work item(s) and {PrCount} pull request(s) across {ProjectCount} project(s) for {AdoLogin} (organization {Organization}){StaleSuffix}",
                workItems.Count, pullRequests.Count, projects.Count, profile.AdoLogin, profile.Organization,
                staleProjectCount > 0 ? $" ({staleProjectCount} stale project(s) skipped, cache invalidated)" : string.Empty);

            var closedStates = await ResolveClosedStatesAsync(profile, accessToken, workItems, ct);
            changedItems.AddRange(await UpsertWorkItemsAsync(profile, workItems, closedStates));
            changedItems.AddRange(await UpsertPullRequestsAsync(profile, pullRequests));

            // At least one cached project 404'd (renamed/deleted/access revoked since it was last
            // discovered) — drop the cache so the *next* sync re-runs discovery instead of hitting
            // the same dead project on every future sync until the 24h TTL happens to expire.
            if (staleProjectCount > 0)
            {
                profile.ProjectsJson = null;
                profile.ProjectsSyncedAt = null;
                await repository.UpdateAsync(profile);
            }

            // 403 only means this project (or scope) is off-limits for the PAT, not that the PAT is
            // dead — the other projects were synced above; surface the gap instead of invalidating.
            if (forbiddenProjects.Count > 0)
            {
                throw new IntegrationSyncException(
                    $"Organization '{profile.Organization}': access denied (403) for project(s) {string.Join(", ", forbiddenProjects)} — check the PAT scopes/permissions.",
                    changedItems);
            }
        }
        catch (Exception ex) when (IsUnauthorized(ex))
        {
            await MarkInvalidAsync(profile, ex);
            throw new IntegrationSyncException(
                $"Organization '{profile.Organization}': token rejected (401) — reconnect it in Settings.", changedItems, ex);
        }

        logger.LogDebug("[ADO] Synchronization completed for {AdoLogin} (organization {Organization})", profile.AdoLogin, profile.Organization);
        return changedItems;
    }

    /// <summary>
    /// Returns the cached project list from <see cref="AdoProfile.ProjectsJson"/> when it's still
    /// fresh, otherwise re-discovers it (a single <see cref="IAdoClient.GetProjectsAsync"/> call for
    /// this profile's organization) and persists the refreshed cache — saving a discovery call on
    /// every normal/incremental sync.
    /// </summary>
    private async Task<IReadOnlyList<AdoProjectRef>> ResolveProjectsAsync(
        AdoProfile profile,
        string accessToken,
        bool forceFullSync,
        CancellationToken ct)
    {
        var cacheIsStale = forceFullSync
            || string.IsNullOrEmpty(profile.ProjectsJson)
            || profile.ProjectsSyncedAt is null
            || DateTimeOffset.UtcNow - profile.ProjectsSyncedAt > ProjectsCacheTtl;

        if (!cacheIsStale)
        {
            var cached = JsonSerializer.Deserialize<List<AdoProjectRef>>(profile.ProjectsJson!);
            if (cached is { Count: > 0 })
            {
                return cached;
            }
        }

        var projects = await adoClient.GetProjectsAsync(accessToken, profile.Organization, ct);
        var projectRefs = projects.Select(p => new AdoProjectRef(p.Id, p.Name)).DistinctBy(p => p.Id).ToList();

        profile.ProjectsJson = JsonSerializer.Serialize(projectRefs);
        profile.ProjectsSyncedAt = DateTimeOffset.UtcNow;
        await repository.UpdateAsync(profile);

        return projectRefs;
    }

    /// <summary>
    /// Runs the work item WIQL+batch and the two PR searches (creator/reviewer) for a single
    /// project — 4 calls total (1 WIQL + 1 batch + 2 PR searches), the unit of parallelism across
    /// projects in <see cref="SyncProfileAsync"/>. A 404 anywhere in here means the project itself
    /// is gone/inaccessible (renamed, deleted, permissions revoked — the cached project list is
    /// stale) rather than a real error, so it's isolated to this one project (<see cref="ProjectIsStale"/>)
    /// instead of failing the whole <c>Task.WhenAll</c> batch and losing every other project's results.
    /// </summary>
    private async Task<(List<AdoWorkItemDTO> WorkItems, List<(AdoPullRequestDTO PullRequest, InboxReason Reason)> PullRequests, bool ProjectIsStale, string? ForbiddenProject)> SyncProjectAsync(
        AdoProfile profile,
        string accessToken,
        AdoProjectRef project,
        DateTimeOffset? updatedSince,
        bool isInitialSync,
        CancellationToken ct)
    {
        var workItems = new List<AdoWorkItemDTO>();
        var pullRequests = new List<(AdoPullRequestDTO, InboxReason)>();
        string? forbidden = null;
        try
        {
            try
            {
                var wiql = BuildWiql(updatedSince, isInitialSync);
                var ids = await adoClient.QueryWorkItemIdsAsync(accessToken, profile.Organization, project.Name, wiql, ct);
                if (ids.Count > 0)
                {
                    workItems = (await adoClient.GetWorkItemsBatchAsync(accessToken, profile.Organization, project.Name, ids, ct)).ToList();
                }
            }
            catch (Exception ex) when (IsForbidden(ex))
            {
                logger.LogWarning(ex, "[ADO] Access denied (403) reading work items of project '{Project}' ({Organization})", project.Name, profile.Organization);
                forbidden = $"{project.Name} (work items)";
            }

            // Two separate searches (creatorId / reviewerId) rather than one, since Azure DevOps'
            // pull request search criteria only accepts one identity filter per call — the search also
            // doubles as reason-inference: whichever call a PR came from tells us Authored vs
            // ReviewRequested without needing extra client-side comparisons. A first-ever sync only
            // asks for currently-active PRs (mirrors GitHub's "is:open" initial-sync bound). An
            // incremental sync needs to catch closes/abandons too, but Azure DevOps' PR search has no
            // "modified since" filter for status=All — only "closed since" (searchCriteria.minTime +
            // queryTimeRangeType=Closed), which excludes still-open PRs entirely. So an incremental
            // sync issues two bounded calls per identity instead: one unbounded Active (small, catches
            // anything currently open) plus one closedSince-bounded All (catches anything closed since
            // the last sync) — never an unbounded full-history "all" call, which would otherwise
            // re-fetch every PR ever closed in the project on every single incremental tick.
            var seenIds = new HashSet<int>();

            async Task FetchAsync(string? creatorId, string? reviewerId, InboxReason reason)
            {
                IReadOnlyList<AdoPullRequestDTO> results;
                if (isInitialSync)
                {
                    results = await adoClient.GetPullRequestsAsync(
                        accessToken, profile.Organization, project.Name, AdoPullRequestSearchStatus.Active,
                        reviewerId: reviewerId, creatorId: creatorId, ct: ct);
                }
                else
                {
                    var active = await adoClient.GetPullRequestsAsync(
                        accessToken, profile.Organization, project.Name, AdoPullRequestSearchStatus.Active,
                        reviewerId: reviewerId, creatorId: creatorId, ct: ct);
                    var recentlyClosed = await adoClient.GetPullRequestsAsync(
                        accessToken, profile.Organization, project.Name, AdoPullRequestSearchStatus.All,
                        reviewerId: reviewerId, creatorId: creatorId, closedSince: updatedSince, ct: ct);
                    results = [.. active, .. recentlyClosed];
                }

                foreach (var pr in results)
                {
                    if (seenIds.Add(pr.PullRequestId))
                    {
                        pullRequests.Add((pr, reason));
                    }
                }
            }

            try
            {
                await FetchAsync(creatorId: profile.AdoUserId, reviewerId: null, InboxReason.Authored);
                await FetchAsync(creatorId: null, reviewerId: profile.AdoUserId, InboxReason.ReviewRequested);
            }
            catch (Exception ex) when (IsForbidden(ex))
            {
                logger.LogWarning(ex, "[ADO] Access denied (403) reading pull requests of project '{Project}' ({Organization})", project.Name, profile.Organization);
                forbidden = forbidden is null ? $"{project.Name} (pull requests)" : $"{project.Name}";
            }

            return (workItems, pullRequests, false, forbidden);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            logger.LogWarning(
                "[ADO] Project '{Project}' ({Organization}) returned 404 — likely renamed/deleted/inaccessible since it was last discovered; skipping it for this sync",
                project.Name, profile.Organization);
            return ([], [], true, null);
        }
    }

    /// <summary>
    /// Builds the WIQL used to find work items "assigned to or authored by" the current user.
    /// Work items have no universal "open" state across Azure DevOps process templates, so unlike
    /// GitHub's PR-based initial sync (which just asks for <c>is:open</c>), a first-time sync is
    /// bounded by a rolling date cutoff instead (<see cref="AdoOptions.InitialSyncLookbackDays"/>) —
    /// this keeps the initial call's payload/cost bounded regardless of project age, without relying
    /// on state names that vary per template (Agile/Scrum/Basic/CMMI).
    /// </summary>
    private string BuildWiql(DateTimeOffset? updatedSince, bool isInitialSync)
    {
        var where = "([System.AssignedTo] = @Me OR [System.CreatedBy] = @Me)";
        var since = isInitialSync
            ? DateTimeOffset.UtcNow.AddDays(-options.Value.InitialSyncLookbackDays)
            : updatedSince;
        if (since is { } cutoff)
        {
            // WIQL date literals are 'YYYY-MM-DD' — no time-of-day precision.
            where += $" AND [System.ChangedDate] >= '{cutoff:yyyy-MM-dd}'";
        }

        return $"SELECT [System.Id] FROM WorkItems WHERE {where} ORDER BY [System.ChangedDate] DESC";
    }

    private async Task<IReadOnlyList<InboxItemChange>> UpsertWorkItemsAsync(AdoProfile profile, List<AdoWorkItemDTO> workItems, ClosedStates closedStates)
    {
        if (workItems.Count == 0)
        {
            return [];
        }

        var externalIds = workItems.Select(w => w.Id.ToString()).Distinct().ToList();

        // Matched by organization + external id rather than full scope: work item ids are unique per
        // organization, and a work item moved to another project/team must update in place
        // instead of being re-created under its new scope.
        var existingItems = await inboxItemRepository.GetExistingItemsByScopePrefixAsync(
            profile.UserId, ItemSource.Ado, ItemType.WorkItem, $"{profile.Organization}/", externalIds);
        var existingByKey = existingItems.ToDictionary(i => i.ExternalId!);

        var newItems = new List<InboxItem>();
        var newItemKeys = new HashSet<string>();
        var updatedItems = new List<InboxItem>();
        var hasSilentUpdates = false;

        foreach (var workItem in workItems)
        {
            var key = workItem.Id.ToString();
            if (existingByKey.TryGetValue(key, out var existing))
            {
                switch (UpdateExistingWorkItem(existing, workItem, profile, closedStates))
                {
                    case WorkItemUpdate.Meaningful:
                        updatedItems.Add(existing);
                        break;
                    case WorkItemUpdate.ActivityOnly:
                        hasSilentUpdates = true;
                        break;
                }
            }
            else if (newItemKeys.Add(key))
            {
                // Guards against the same work item id appearing more than once in this batch
                // (e.g. a project list momentarily containing a duplicate entry) — without this,
                // every duplicate occurrence would otherwise create its own separate InboxItem row,
                // since existingByKey only reflects rows already persisted before this call started.
                newItems.Add(CreateWorkItem(profile, profile.Organization, workItem, closedStates));
            }
        }

        if (newItems.Count > 0)
        {
            await inboxItemRepository.AddRangeAsync(newItems);
        }

        if (newItems.Count > 0 || updatedItems.Count > 0 || hasSilentUpdates)
        {
            await inboxItemRepository.SaveChangesAsync();
        }

        if (updatedItems.Count > 0)
        {
            await inboxItemRepository.SyncAttachedNotesStateAsync(updatedItems);
        }

        logger.LogDebug(
            "[ADO] Upserted work items for {AdoLogin}: {NewCount} new, {UpdatedCount} updated",
            profile.AdoLogin, newItems.Count, updatedItems.Count);
        return [
            .. newItems.Select(item => new InboxItemChange(item, ItemChangeKind.Created)),
            .. updatedItems.Select(item => new InboxItemChange(item, ItemChangeKind.Updated))
        ];
    }

    private async Task<IReadOnlyList<InboxItemChange>> UpsertPullRequestsAsync(AdoProfile profile, List<(AdoPullRequestDTO PullRequest, InboxReason Reason)> pullRequests)
    {
        if (pullRequests.Count == 0)
        {
            return [];
        }

        var repositories = pullRequests.Select(p => BuildPrRepository(profile.Organization, p.PullRequest)).Distinct().ToList();
        var externalIds = pullRequests.Select(p => p.PullRequest.PullRequestId.ToString()).Distinct().ToList();

        var existingItems = await inboxItemRepository.GetExistingItemsAsync(
            profile.UserId, ItemSource.Ado, ItemType.PR, repositories, externalIds);
        var existingByKey = existingItems.ToDictionary(i => (i.Scope!, i.ExternalId!));

        var newItems = new List<InboxItem>();
        var newItemKeys = new HashSet<(string Repository, string ExternalId)>();
        var updatedItems = new List<InboxItem>();

        foreach (var (pr, reason) in pullRequests)
        {
            var key = (BuildPrRepository(profile.Organization, pr), pr.PullRequestId.ToString());
            if (existingByKey.TryGetValue(key, out var existing))
            {
                if (UpdateExistingPullRequest(existing, pr))
                {
                    updatedItems.Add(existing);
                }
            }
            else if (newItemKeys.Add(key))
            {
                // See the matching guard in UpsertWorkItemsAsync — protects against the same PR
                // appearing more than once in this batch (e.g. across duplicate project entries).
                newItems.Add(CreatePullRequest(profile, profile.Organization, pr, reason));
            }
        }

        if (newItems.Count > 0)
        {
            await inboxItemRepository.AddRangeAsync(newItems);
        }

        if (newItems.Count > 0 || updatedItems.Count > 0)
        {
            await inboxItemRepository.SaveChangesAsync();
        }

        if (updatedItems.Count > 0)
        {
            await inboxItemRepository.SyncAttachedNotesStateAsync(updatedItems);
        }

        logger.LogDebug(
            "[ADO] Upserted pull requests for {AdoLogin}: {NewCount} new, {UpdatedCount} updated",
            profile.AdoLogin, newItems.Count, updatedItems.Count);
        return [
            .. newItems.Select(item => new InboxItemChange(item, ItemChangeKind.Created)),
            .. updatedItems.Select(item => new InboxItemChange(item, ItemChangeKind.Updated))
        ];
    }

    /// <summary>"{organization}/{project}/{repo}" — disambiguates repos with the same name across different ADO projects and organizations.</summary>
    private static string BuildPrRepository(string organization, AdoPullRequestDTO pr) => $"{organization}/{pr.Repository.Project.Name}/{pr.Repository.Name}";

    /// <summary>
    /// "{organization}/{project}/{team}" — the team is the first area path segment below the project
    /// (<c>Project\Team\Sub</c> → <c>Team</c>); items filed directly under the project root have no
    /// team, so the scope is just "{organization}/{project}".
    /// </summary>
    private static string BuildWorkItemScope(string organization, AdoWorkItemDTO workItem)
    {
        var project = workItem.Fields.TeamProject;
        var areaSegments = workItem.Fields.AreaPath?.Split('\\', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return areaSegments is { Length: > 1 }
            ? $"{organization}/{project}/{areaSegments[1]}"
            : $"{organization}/{project}";
    }

    private static WorkItemUpdate UpdateExistingWorkItem(InboxItem existing, AdoWorkItemDTO workItem, AdoProfile profile, ClosedStates closedStates)
    {
        var isClosed = closedStates.IsClosed(workItem);
        var wasClosed = existing.State.IsClosed;
        var hasActivityChange = existing.ActivityAt != workItem.Fields.ChangedDate;
        var closedStateChanged = isClosed != wasClosed;
        // Re-evaluated on every sync rather than only at creation — e.g. an item the user
        // authored can later be assigned to them (or vice versa), and "assigned to me" should
        // always win over a stale "authored by me" reason from before that change (see
        // InferWorkItemReason's doc comment for the full priority rationale).
        var newReason = InferWorkItemReason(workItem, profile);
        var reasonChanged = existing.Reason != newReason;
        var scopeChanged = ScopeChanged(existing, workItem, profile.Organization);

        var newCommentCount = workItem.Fields.CommentCount ?? existing.CommentCount;
        var commentsChanged = existing.CommentCount != newCommentCount;
        var titleChanged = existing.Title != workItem.Fields.Title;
        var newType = MapWorkItemType(workItem.Fields.WorkItemType);
        var typeChanged = existing.Type != newType;
        // ChangedDate alone also moves when a link (e.g. a GitHub PR) is attached, so it is not
        // proof of real activity — only the tracked values below re-open a handled item.
        var meaningfulChange = titleChanged || commentsChanged || closedStateChanged || reasonChanged || scopeChanged;

        if (!hasActivityChange && !meaningfulChange && !typeChanged)
        {
            return WorkItemUpdate.None;
        }

        existing.Type = newType;
        existing.Scope = BuildWorkItemScope(profile.Organization, workItem);
        existing.Title = workItem.Fields.Title;
        existing.CommentCount = newCommentCount;
        existing.ActivityAt = workItem.Fields.ChangedDate ?? existing.ActivityAt;
        existing.UpdatedAt = DateTimeOffset.UtcNow;
        existing.State.IsClosed = isClosed;
        existing.Reason = newReason;
        if (!meaningfulChange)
        {
            return WorkItemUpdate.ActivityOnly;
        }

        if (closedStateChanged && isClosed)
        {
            existing.State.IsDone = true;
        }
        else
        {
            existing.State.IsDone = false;
        }

        return WorkItemUpdate.Meaningful;
    }

    /// <summary>Maps ADO's process-specific <c>System.WorkItemType</c> to <see cref="ItemType"/>; unknown kinds stay generic <see cref="ItemType.WorkItem"/>.</summary>
    internal static ItemType MapWorkItemType(string? workItemType) =>
        workItemType?.Trim().ToLowerInvariant() switch
        {
            "bug" => ItemType.Bug,
            "task" => ItemType.Task,
            "user story" or "product backlog item" => ItemType.UserStory,
            "feature" => ItemType.Feature,
            "epic" => ItemType.Epic,
            _ => ItemType.WorkItem
        };

    private enum WorkItemUpdate
    {
        None,
        /// <summary>Only ChangedDate moved (e.g. a link was attached): persisted silently, no event, stays done.</summary>
        ActivityOnly,
        Meaningful
    }

    private static InboxItem CreateWorkItem(AdoProfile profile, string organization, AdoWorkItemDTO workItem, ClosedStates closedStates)
    {
        var isClosed = closedStates.IsClosed(workItem);
        return new InboxItem
        {
            InboxId = profile.UserId,
            Source = ItemSource.Ado,
            Type = MapWorkItemType(workItem.Fields.WorkItemType),
            ExternalId = workItem.Id.ToString(),
            Scope = BuildWorkItemScope(organization, workItem),
            Title = workItem.Fields.Title,
            Reason = InferWorkItemReason(workItem, profile),
            CommentCount = workItem.Fields.CommentCount ?? 0,
            ActivityAt = workItem.Fields.ChangedDate ?? DateTimeOffset.UtcNow,
            CreatedAt = workItem.Fields.CreatedDate ?? DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            State = new InboxItemState { IsDone = isClosed, IsClosed = isClosed }
        };
    }

    private static bool UpdateExistingPullRequest(InboxItem existing, AdoPullRequestDTO pr)
    {
        var isClosed = IsClosedPullRequest(pr);
        var wasClosed = existing.State.IsClosed;
        var activity = pr.ClosedDate ?? pr.CreationDate;
        var hasActivityChange = existing.ActivityAt != activity;
        var closedStateChanged = isClosed != wasClosed;

        if (!hasActivityChange && !closedStateChanged)
        {
            return false;
        }

        existing.Title = pr.Title;
        existing.ActivityAt = activity;
        existing.UpdatedAt = DateTimeOffset.UtcNow;
        existing.State.IsClosed = isClosed;
        if (closedStateChanged && isClosed)
        {
            existing.State.IsDone = true;
        }
        else if (hasActivityChange || closedStateChanged)
        {
            existing.State.IsDone = false;
        }

        return true;
    }

    private static InboxItem CreatePullRequest(AdoProfile profile, string organization, AdoPullRequestDTO pr, InboxReason reason)
    {
        var isClosed = IsClosedPullRequest(pr);
        return new InboxItem
        {
            InboxId = profile.UserId,
            Source = ItemSource.Ado,
            Type = ItemType.PR,
            ExternalId = pr.PullRequestId.ToString(),
            Scope = BuildPrRepository(organization, pr),
            Title = pr.Title,
            Reason = reason,
            ActivityAt = pr.ClosedDate ?? pr.CreationDate,
            CreatedAt = pr.CreationDate,
            UpdatedAt = DateTimeOffset.UtcNow,
            State = new InboxItemState { IsDone = isClosed, IsClosed = isClosed }
        };
    }

    /// <summary>
    /// Resolves, per (project, work item type) present in this batch, which states are in a finished
    /// category (Completed/Removed/Resolved). Process templates can rename or add states
    /// ("Completed", "Cancelled", custom ones…), so the name list alone misses closed items; types whose
    /// states can't be read (403, network…) fall back to <see cref="ClosedWorkItemStates"/>. Results
    /// are cached since a type's states change rarely.
    /// </summary>
    private async Task<ClosedStates> ResolveClosedStatesAsync(
        AdoProfile profile,
        string accessToken,
        IReadOnlyCollection<AdoWorkItemDTO> workItems,
        CancellationToken ct)
    {
        var byType = new Dictionary<(string Project, string Type), HashSet<string>>();
        var types = workItems
            .Where(w => !string.IsNullOrEmpty(w.Fields.TeamProject) && !string.IsNullOrEmpty(w.Fields.WorkItemType))
            .Select(w => (Project: w.Fields.TeamProject!, Type: w.Fields.WorkItemType!))
            .Distinct();

        foreach (var (project, type) in types)
        {
            var cacheKey = $"ado-closed-states:{profile.Organization}:{project}:{type}".ToLowerInvariant();
            if (!cache.TryGetValue(cacheKey, out HashSet<string>? closed) || closed is null)
            {
                try
                {
                    var states = await adoClient.GetWorkItemTypeStatesAsync(accessToken, profile.Organization, project, type, ct);
                    if (states is not { Count: > 0 })
                    {
                        continue;
                    }

                    closed = states
                        .Where(s => s.Category is { } category && ClosedStateCategories.Contains(category, StringComparer.OrdinalIgnoreCase))
                        .Select(s => s.Name)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    cache.Set(cacheKey, closed, StateCategoriesCacheTtl);
                }
                catch (Exception ex) when (ex is not OperationCanceledException && !IsUnauthorized(ex))
                {
                    logger.LogDebug(ex, "[ADO] Could not read states of type '{Type}' in project '{Project}'; using the built-in closed state names", type, project);
                    continue;
                }
            }

            byType[(project.ToLowerInvariant(), type.ToLowerInvariant())] = closed;
        }

        return new ClosedStates(byType);
    }

    /// <summary>Decides whether a work item is closed from its type's state categories, or by state name when the categories are unknown.</summary>
    private sealed class ClosedStates(Dictionary<(string Project, string Type), HashSet<string>> byType)
    {
        public bool IsClosed(AdoWorkItemDTO workItem)
        {
            if (workItem.Fields.State is not { } state)
            {
                return false;
            }

            var key = ((workItem.Fields.TeamProject ?? string.Empty).ToLowerInvariant(), (workItem.Fields.WorkItemType ?? string.Empty).ToLowerInvariant());
            return byType.TryGetValue(key, out var closed)
                ? closed.Contains(state)
                : ClosedWorkItemStates.Contains(state, StringComparer.OrdinalIgnoreCase);
        }
    }

    private static bool IsClosedPullRequest(AdoPullRequestDTO pr) =>
        AdoPullRequestSearchStatusExtensions.ParseStatus(pr.Status) != AdoPullRequestSearchStatus.Active;

    /// <summary>
    /// "Assigned to me" vs "authored by me": <see cref="AdoWorkItemFieldsDTO.AssignedTo"/> takes
    /// priority over <see cref="AdoWorkItemFieldsDTO.CreatedBy"/> — a work item the current user
    /// both created and is currently assigned to is more actionable as "assigned to me" than
    /// "authored by me" (mirrors how GitHub's reason inference treats an active review/assignment
    /// as more relevant than plain authorship). Falls back to "authored" only when the current user
    /// isn't the assignee, and to "assigned" if neither identity matches (WIQL only ever returns
    /// items matching <c>AssignedTo = @Me OR CreatedBy = @Me</c>, so one of the two always should).
    /// Matching is done via identity id primarily, but some Azure DevOps organizations (notably ones
    /// migrated between identity providers) return a different "id" from <c>_apis/connectionData</c>
    /// than the one embedded in work item identity-ref fields — so the profile's stored email
    /// (<see cref="AdoProfile.AdoEmail"/>) is checked too as a resilient fallback, since
    /// <c>uniqueName</c> stays stable across both surfaces.
    /// </summary>
    private static InboxReason InferWorkItemReason(AdoWorkItemDTO workItem, AdoProfile profile)
    {
        if (IsMe(workItem.Fields.AssignedTo, profile))
        {
            return InboxReason.Assigned;
        }

        if (IsMe(workItem.Fields.CreatedBy, profile))
        {
            return InboxReason.Authored;
        }

        return InboxReason.Assigned;
    }

    /// <summary>True when the work item was moved (e.g. to another project or team) since the last sync.</summary>
    private static bool ScopeChanged(InboxItem existing, AdoWorkItemDTO workItem, string organization) =>
        !string.Equals(existing.Scope, BuildWorkItemScope(organization, workItem), StringComparison.Ordinal);

    private static bool IsMe(AdoIdentityRefDTO? identity, AdoProfile profile) =>
        string.Equals(identity?.Id, profile.AdoUserId, StringComparison.OrdinalIgnoreCase)
        || (!string.IsNullOrEmpty(profile.AdoEmail) && string.Equals(identity?.UniqueName, profile.AdoEmail, StringComparison.OrdinalIgnoreCase));

    private async Task MarkInvalidAsync(AdoProfile profile, Exception ex)
    {
        // The stored PAT was rejected by Azure DevOps — most likely expired/revoked. Flag it so the
        // user is prompted to reconnect rather than failing silently on every future sync attempt.
        logger.LogWarning(ex, "[ADO] Token rejected for {AdoLogin} — marking integration invalid", profile.AdoLogin);
        profile.Status = Sync.Domain.IntegrationStatus.Invalid;
        await repository.UpdateAsync(profile);
    }

    /// <summary>
    /// Only 401 means the token itself is dead. 403 means "this token may not do that" (a project or
    /// scope it can't access) and must not flag the whole integration invalid.
    /// </summary>
    private static bool IsUnauthorized(Exception ex) =>
        ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized };

    private static bool IsForbidden(Exception ex) =>
        ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden };

    /// <summary>Single-item detail reads keep the strict reading: any 401/403 means the stored token can't do what the UI needs.</summary>
    private static bool IsAuthRejected(Exception ex) => IsUnauthorized(ex) || IsForbidden(ex);
}
