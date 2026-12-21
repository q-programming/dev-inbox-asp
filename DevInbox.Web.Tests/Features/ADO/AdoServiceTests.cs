using DevInbox.Web.Features.Sync.Domain;
using DevInbox.Web.Common;
using DevInbox.Web.Features.ADO;
using DevInbox.Web.Features.ADO.Client;
using DevInbox.Web.Features.ADO.Client.DTO;
using DevInbox.Web.Features.ADO.Config;
using DevInbox.Web.Features.ADO.Domain;
using DevInbox.Web.Features.Inbox.Domain;
using AdoLinkRelation = DevInbox.Web.Infrastructure.OpenApi.Generated.AdoLinkRelation;
using DomainIntegrationStatus = DevInbox.Web.Features.Sync.Domain.IntegrationStatus;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DevInbox.Web.Tests.Features.ADO;

/// <summary>Tests for <see cref="AdoService"/> — work item / pull request details and the work item sync.</summary>
public class AdoServiceTests
{
    private const long UserId = 42;
    private const string Pat = "ado_pat_123";
    private const string Organization = "contoso";
    private const string Project = "Alpha";
    private const string Repository = "alpha-service";
    private const string ProjectScope = $"{Organization}/{Project}";
    private const string OrganizationScopePrefix = $"{Organization}/";
    private const int WorkItemId = 501;
    private const string Title = "Implement inbox sync retry policy";
    private const string UserEmail = "jane@contoso.com";
    private const string UserName = "Jane Doe";

    private static readonly DateTimeOffset StoredActivityAt = new(2026, 1, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset IncomingChangedAt = new(2026, 1, 20, 9, 0, 0, TimeSpan.Zero);

    private static class RelationType
    {
        public const string Parent = "System.LinkTypes.Hierarchy-Reverse";
        public const string Child = "System.LinkTypes.Hierarchy-Forward";
        public const string Related = "System.LinkTypes.Related";
        public const string Duplicate = "System.LinkTypes.Duplicate-Forward";
        public const string RemoteRelated = "System.LinkTypes.Remote.Related";
        public const string Artifact = "ArtifactLink";
        public const string Attachment = "AttachedFile";
    }

    private readonly IAdoProfileRepository _profileRepository;
    private readonly IInboxItemRepository _inboxItemRepository;
    private readonly IAdoClient _adoClient;
    private readonly AdoService _service;

    public AdoServiceTests()
    {
        _profileRepository = Substitute.For<IAdoProfileRepository>();
        _inboxItemRepository = Substitute.For<IInboxItemRepository>();
        _adoClient = Substitute.For<IAdoClient>();
        _service = new AdoService(
            _profileRepository,
            _inboxItemRepository,
            _adoClient,
            Options.Create(new AdoOptions()),
            new MemoryCache(new MemoryCacheOptions()),
            Substitute.For<ILogger<AdoService>>());

        _profileRepository.GetByUserIdAndOrganizationAsync(UserId, Organization).Returns(CreateProfile(UserId));
    }

    // -------------------------------------------------------------------------
    // GetDetailsAsync
    // -------------------------------------------------------------------------

    [Fact(DisplayName = "GetDetailsAsync should fetch and map a work item's full details, including description, parent and comments")]
    public async Task GetDetailsAsyncShouldReturnWorkItemDetailsAsync()
    {
        var item = CreateWorkItemInboxItem(id: 1);
        ArrangeWorkItemDetail(new AdoWorkItemDTO
        {
            Id = WorkItemId,
            Fields = new AdoWorkItemFieldsDTO
            {
                Title = Title,
                WorkItemType = "User Story",
                State = "Active",
                TeamProject = Project,
                AreaPath = "Alpha\\Backend",
                Tags = "backend; sync",
                Description = "Full work item description",
                AcceptanceCriteria = "Retries up to 3 times",
                ReproSteps = "1. Trigger sync",
                AssignedTo = new AdoIdentityRefDTO { DisplayName = "John Doe", UniqueName = "john@doe.com" },
                CreatedDate = new DateTimeOffset(2026, 1, 10, 9, 0, 0, TimeSpan.Zero),
                ChangedDate = new DateTimeOffset(2026, 1, 14, 15, 30, 0, TimeSpan.Zero)
            },
            Relations = [Relation(RelationType.Parent, WorkItemApiUrl(400))]
        });
        _adoClient.GetWorkItemCommentsAsync(Pat, Organization, Project, WorkItemId, Arg.Any<CancellationToken>()).Returns(
        [
            new AdoWorkItemCommentDTO
            {
                Text = "Looks good",
                CreatedBy = new AdoIdentityRefDTO { DisplayName = "Jane Smith" },
                CreatedDate = new DateTimeOffset(2026, 1, 13, 0, 0, 0, TimeSpan.Zero)
            }
        ]);

        var result = await _service.GetDetailsAsync(item, CancellationToken.None);

        Assert.Equal("501", result.WorkItemId);
        Assert.Equal(Project, result.Project);
        Assert.Equal(Title, result.Title);
        Assert.Equal("User Story", result.WorkItemType);
        Assert.Equal("Active", result.State);
        Assert.Equal("Full work item description", result.Description);
        Assert.Equal("Retries up to 3 times", result.AcceptanceCriteria);
        Assert.Equal("1. Trigger sync", result.ReproSteps);
        Assert.Equal("Alpha\\Backend", result.Area);
        Assert.Equal("John Doe", result.AssignedTo.DisplayName);
        Assert.Contains("backend", result.Tags);
        Assert.Contains("sync", result.Tags);
        Assert.NotNull(result.Parent);
        Assert.Equal("400", result.Parent.Id);
        Assert.Equal($"https://dev.azure.com/{Organization}/{Project}/_workitems/edit/{WorkItemId}", result.Url);
        Assert.Single(result.Comments);
        Assert.Equal("Looks good", result.Comments[0].Body);
        Assert.Equal("Jane Smith", result.Comments[0].Author.DisplayName);
    }

    [Fact(DisplayName = "GetDetailsAsync should resolve parent/child/related/other work item links, skipping remote, artifact and attachment links")]
    public async Task GetDetailsAsyncShouldMapLinkedWorkItemsAndIgnoreArtifactLinksAsync()
    {
        var item = CreateWorkItemInboxItem(id: 3);
        ArrangeWorkItemDetail(new AdoWorkItemDTO
        {
            Id = WorkItemId,
            Fields = new AdoWorkItemFieldsDTO { Title = "Item", TeamProject = Project },
            Relations =
            [
                Relation(RelationType.Parent, WorkItemApiUrl(400)),
                Relation(RelationType.Child, WorkItemApiUrl(510)),
                Relation(RelationType.Related, WorkItemApiUrl(520)),
                Relation(RelationType.Duplicate, WorkItemApiUrl(530)),
                Relation(RelationType.RemoteRelated, WorkItemApiUrl(540, organization: "other")),
                Relation(RelationType.Artifact, "vstfs:///GitHub/PullRequest/8c1f%2F42"),
                Relation(RelationType.Attachment, "https://example.com/file")
            ]
        });
        _adoClient.GetWorkItemCommentsAsync(Pat, Organization, Project, WorkItemId, Arg.Any<CancellationToken>()).Returns([]);
        _adoClient.GetWorkItemsBatchAsync(Pat, Organization, Project, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(
        [
            new AdoWorkItemDTO { Id = 400, Fields = new AdoWorkItemFieldsDTO { Title = "Epic", WorkItemType = "Epic", State = "Active", TeamProject = Project } },
            new AdoWorkItemDTO { Id = 510, Fields = new AdoWorkItemFieldsDTO { Title = "Task", WorkItemType = "Task", State = "New", TeamProject = Project } }
        ]);

        var result = await _service.GetDetailsAsync(item, CancellationToken.None);

        Assert.Equal(["400", "510", "520", "530"], result.LinkedWorkItems.Select(l => l.Id));
        Assert.Equal(
            [AdoLinkRelation.Parent, AdoLinkRelation.Child, AdoLinkRelation.Related, AdoLinkRelation.Other],
            result.LinkedWorkItems.Select(l => l.Relation));
        Assert.Equal("Epic", result.LinkedWorkItems.First().Title);
        Assert.Equal("Work item 530", result.LinkedWorkItems.Last().Title);
        Assert.Equal("Epic", result.Parent!.Title);
    }

    [Fact(DisplayName = "GetDetailsAsync should fetch and map a pull request's full details, filtering out system-generated thread comments")]
    public async Task GetDetailsAsyncShouldReturnPullRequestDetailsAsync()
    {
        const int pullRequestId = 2101;
        var item = new InboxItem
        {
            Id = 2,
            InboxId = UserId,
            Type = ItemType.PR,
            Scope = $"{ProjectScope}/{Repository}",
            ExternalId = pullRequestId.ToString()
        };

        _adoClient.GetPullRequestDetailAsync(Pat, Organization, Project, Repository, pullRequestId, Arg.Any<CancellationToken>()).Returns(new AdoPullRequestDTO
        {
            PullRequestId = pullRequestId,
            Title = "Add ADO organization discovery",
            Status = "active",
            Description = "Adds discovery + probe logic for multi-org support.",
            CreationDate = new DateTimeOffset(2026, 1, 13, 10, 0, 0, TimeSpan.Zero),
            CreatedBy = new AdoIdentityRefDTO { DisplayName = "John Doe", UniqueName = "john@doe.com" }
        });
        _adoClient.GetPullRequestThreadsAsync(Pat, Organization, Project, Repository, pullRequestId, Arg.Any<CancellationToken>()).Returns(
        [
            new AdoPullRequestThreadDTO
            {
                Comments =
                [
                    new AdoPullRequestCommentDTO { Content = "LGTM", Author = new AdoIdentityRefDTO { DisplayName = "Jane Smith" }, CommentType = "text" },
                    new AdoPullRequestCommentDTO { Content = "voted 10", Author = new AdoIdentityRefDTO { DisplayName = "Jane Smith" }, CommentType = "system" }
                ]
            }
        ]);

        var result = await _service.GetDetailsAsync(item, CancellationToken.None);

        Assert.Equal("2101", result.WorkItemId);
        Assert.Equal(Project, result.Project);
        Assert.Equal("Add ADO organization discovery", result.Title);
        Assert.Equal("Pull Request", result.WorkItemType);
        Assert.Equal("active", result.State);
        Assert.Equal("Adds discovery + probe logic for multi-org support.", result.Description);
        Assert.Equal(Repository, result.Area);
        Assert.Equal("John Doe", result.AssignedTo.DisplayName);
        Assert.Equal($"https://dev.azure.com/{Organization}/{Project}/_git/{Repository}/pullrequest/{pullRequestId}", result.Url);
        Assert.Single(result.Comments);
        Assert.Equal("LGTM", result.Comments[0].Body);
    }

    [Fact(DisplayName = "GetDetailsAsync should mark the profile invalid and throw ForbiddenException when Azure DevOps rejects the token")]
    public async Task GetDetailsAsyncShouldMarkProfileInvalidOnAuthorizationFailureAsync()
    {
        var item = CreateWorkItemInboxItem(id: 4);
        _adoClient.GetWorkItemDetailAsync(Pat, Organization, WorkItemId, Arg.Any<CancellationToken>())
            .Returns<Task<AdoWorkItemDTO>>(_ => throw new AdoAuthorizationException(System.Net.HttpStatusCode.Forbidden, "workitems", "missing vso.work scope"));

        await Assert.ThrowsAsync<ForbiddenException>(() => _service.GetDetailsAsync(item, CancellationToken.None));

        var profile = await _profileRepository.GetByUserIdAndOrganizationAsync(UserId, Organization);
        Assert.Equal(DomainIntegrationStatus.Invalid, profile!.Status);
    }

    [Fact(DisplayName = "GetDetailsAsync should throw when the inbox item has no repository/organization reference")]
    public async Task GetDetailsAsyncShouldThrowWhenRepositoryMissingAsync()
    {
        var item = new InboxItem { Id = 3, InboxId = UserId, Type = ItemType.WorkItem, ExternalId = "501", Scope = null };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.GetDetailsAsync(item, CancellationToken.None));
    }

    // -------------------------------------------------------------------------
    // SyncWorkItemsAsync — authorization
    // -------------------------------------------------------------------------

    [Fact(DisplayName = "SyncWorkItemsAsync should mark the profile invalid when a project call is rejected with 401 (e.g. missing scope)")]
    public async Task SyncWorkItemsAsyncShouldMarkProfileInvalidOnAuthorizationFailureAsync()
    {
        const long userId = 9;
        var profile = ArrangeSync(userId, workItemIds: []);
        _adoClient.GetPullRequestsAsync(Pat, Organization, Project, Arg.Any<AdoPullRequestSearchStatus>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<AdoPullRequestDTO>>>(_ => throw new AdoAuthorizationException(System.Net.HttpStatusCode.Unauthorized, "pullrequests", "missing vso.code scope"));

        await Assert.ThrowsAsync<IntegrationSyncException>(() => _service.SyncWorkItemsAsync(userId, updatedSince: null));

        Assert.Equal(DomainIntegrationStatus.Invalid, profile.Status);
        await _profileRepository.Received().UpdateAsync(profile);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should keep the profile active but report an incomplete sync when a project call is forbidden (403)")]
    public async Task SyncWorkItemsAsyncShouldNotInvalidateProfileOnForbiddenAsync()
    {
        const long userId = 9;
        var profile = ArrangeSync(userId, workItemIds: []);
        _adoClient.GetPullRequestsAsync(Pat, Organization, Project, Arg.Any<AdoPullRequestSearchStatus>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<AdoPullRequestDTO>>>(_ => throw new AdoAuthorizationException(System.Net.HttpStatusCode.Forbidden, "pullrequests", "missing vso.code scope"));

        await Assert.ThrowsAsync<IntegrationSyncException>(() => _service.SyncWorkItemsAsync(userId, updatedSince: null));

        Assert.Equal(DomainIntegrationStatus.Active, profile.Status);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should report an incomplete sync instead of an empty result when the profile is not active")]
    public async Task SyncWorkItemsAsyncShouldThrowWhenProfileInvalidAsync()
    {
        const long userId = 9;
        var profile = ArrangeSync(userId, workItemIds: []);
        profile.Status = DomainIntegrationStatus.Invalid;

        await Assert.ThrowsAsync<IntegrationSyncException>(() => _service.SyncWorkItemsAsync(userId, updatedSince: null));
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should record the error on the profile when the sync is incomplete")]
    public async Task SyncWorkItemsAsyncShouldRecordErrorOnIncompleteSyncAsync()
    {
        const long userId = 9;
        var profile = ArrangeSync(userId, workItemIds: []);
        profile.Status = DomainIntegrationStatus.Invalid;

        await Assert.ThrowsAsync<IntegrationSyncException>(() => _service.SyncWorkItemsAsync(userId, updatedSince: null));

        Assert.NotNull(profile.LastSyncAt);
        Assert.Contains("reconnect", profile.LastSyncError);
        await _profileRepository.Received().UpdateAsync(profile);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should record a clean result on the profile after a successful sync")]
    public async Task SyncWorkItemsAsyncShouldRecordSuccessAsync()
    {
        const long userId = 9;
        var profile = ArrangeSync(userId, workItemIds: []);

        await _service.SyncWorkItemsAsync(userId, updatedSince: null);

        Assert.NotNull(profile.LastSyncAt);
        Assert.Null(profile.LastSyncError);
    }

    // -------------------------------------------------------------------------
    // SyncWorkItemsAsync — Reason re-evaluation on already-synced work items
    // -------------------------------------------------------------------------

    [Fact(DisplayName = "SyncWorkItemsAsync should update an existing work item's Reason from Authored to Assigned once the current user becomes the assignee")]
    public async Task SyncWorkItemsAsyncShouldUpdateReasonWhenUserBecomesAssigneeAsync()
    {
        const long userId = 7;
        ArrangeSync(userId);
        // AssignedTo takes priority over CreatedBy (see InferWorkItemReason).
        ArrangeIncomingWorkItem(MakeFields(createdBy: AssignedToJane()));
        var existing = ArrangeExistingWorkItem(userId, reason: InboxReason.Authored);

        await _service.SyncWorkItemsAsync(userId);

        Assert.Equal(InboxReason.Assigned, existing.Reason);
        await _inboxItemRepository.Received(1).SaveChangesAsync();
        await _inboxItemRepository.DidNotReceive().AddRangeAsync(Arg.Any<IEnumerable<InboxItem>>());
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should leave Reason unchanged when it hasn't actually changed since the last sync")]
    public async Task SyncWorkItemsAsyncShouldNotUpdateWhenReasonUnchangedAndNoOtherActivityAsync()
    {
        const long userId = 8;
        ArrangeSync(userId);
        ArrangeIncomingWorkItem(MakeFields(changedAt: StoredActivityAt));
        var existing = ArrangeExistingWorkItem(userId);

        await _service.SyncWorkItemsAsync(userId);

        Assert.Equal(InboxReason.Assigned, existing.Reason);
        await _inboxItemRepository.DidNotReceive().SaveChangesAsync();
    }

    // -------------------------------------------------------------------------
    // SyncWorkItemsAsync — "to do" marker (done items only reopen on real activity)
    // -------------------------------------------------------------------------

    [Fact(DisplayName = "SyncWorkItemsAsync should keep a done work item done when only ChangedDate moved (e.g. a GitHub link was attached)")]
    public async Task SyncWorkItemsAsyncShouldKeepDoneWhenOnlyChangedDateMovedAsync()
    {
        var existing = await SyncExistingWorkItemAsync(10, MakeFields(commentCount: 2), storedCommentCount: 2);

        Assert.True(existing.State.IsDone);
        Assert.Equal(IncomingChangedAt, existing.ActivityAt);
        await _inboxItemRepository.Received(1).SaveChangesAsync();
        await _inboxItemRepository.DidNotReceive().SyncAttachedNotesStateAsync(Arg.Any<IEnumerable<InboxItem>>());
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should reopen a done work item when its comment count increased")]
    public async Task SyncWorkItemsAsyncShouldReopenWhenCommentCountIncreasedAsync()
    {
        var existing = await SyncExistingWorkItemAsync(11, MakeFields(commentCount: 3), storedCommentCount: 2);

        Assert.False(existing.State.IsDone);
        Assert.Equal(3, existing.CommentCount);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should reopen a done work item when its title changed")]
    public async Task SyncWorkItemsAsyncShouldReopenWhenTitleChangedAsync()
    {
        var existing = await SyncExistingWorkItemAsync(12, MakeFields(title: "Renamed item", commentCount: 2), storedCommentCount: 2);

        Assert.False(existing.State.IsDone);
        Assert.Equal("Renamed item", existing.Title);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should mark a work item closed and done when it was closed in ADO")]
    public async Task SyncWorkItemsAsyncShouldMarkDoneWhenClosedAsync()
    {
        var existing = await SyncExistingWorkItemAsync(13, MakeFields(state: "Closed", commentCount: 2), storedCommentCount: 2, startDone: false);

        Assert.True(existing.State.IsClosed);
        Assert.True(existing.State.IsDone);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should treat a custom state whose category is Completed or Removed as closed")]
    public async Task SyncWorkItemsAsyncShouldCloseByStateCategoryAsync()
    {
        _adoClient.GetWorkItemTypeStatesAsync(Pat, Organization, Project, "Task", Arg.Any<CancellationToken>())
            .Returns([
                new AdoWorkItemTypeStateDTO { Name = "Doing", Category = "InProgress" },
                new AdoWorkItemTypeStateDTO { Name = "Shipped", Category = "Completed" },
                new AdoWorkItemTypeStateDTO { Name = "Cancelled", Category = "Removed" }
            ]);

        var shipped = await SyncExistingWorkItemAsync(14, MakeFields(state: "Shipped", workItemType: "Task", commentCount: 2), storedCommentCount: 2, startDone: false);

        Assert.True(shipped.State.IsClosed);
        Assert.True(shipped.State.IsDone);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should not treat a state as closed by name when its category says it is still open")]
    public async Task SyncWorkItemsAsyncShouldTrustCategoryOverNameAsync()
    {
        _adoClient.GetWorkItemTypeStatesAsync(Pat, Organization, Project, "Task", Arg.Any<CancellationToken>())
            .Returns([new AdoWorkItemTypeStateDTO { Name = "Done", Category = "InProgress" }]);

        var existing = await SyncExistingWorkItemAsync(15, MakeFields(state: "Done", workItemType: "Task", commentCount: 2), storedCommentCount: 2, startDone: false);

        Assert.False(existing.State.IsClosed);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should fall back to the built-in closed state names when the type's states cannot be read")]
    public async Task SyncWorkItemsAsyncShouldFallBackToStateNamesAsync()
    {
        _adoClient.GetWorkItemTypeStatesAsync(Pat, Organization, Project, "Task", Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<AdoWorkItemTypeStateDTO>>>(_ => throw new HttpRequestException("boom", null, System.Net.HttpStatusCode.Forbidden));

        var existing = await SyncExistingWorkItemAsync(16, MakeFields(state: "Closed", workItemType: "Task", commentCount: 2), storedCommentCount: 2, startDone: false);

        Assert.True(existing.State.IsClosed);
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should correct the stored type of an existing generic work item without reopening it")]
    public async Task SyncWorkItemsAsyncShouldCorrectStoredTypeSilentlyAsync()
    {
        var existing = await SyncExistingWorkItemAsync(15, MakeFields(workItemType: "Bug", commentCount: 2), storedCommentCount: 2);

        Assert.Equal(ItemType.Bug, existing.Type);
        Assert.True(existing.State.IsDone);
        await _inboxItemRepository.Received(1).SaveChangesAsync();
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should create a new work item with its comment count and not-done state")]
    public async Task SyncWorkItemsAsyncShouldCreateNewWorkItemWithCommentCountAsync()
    {
        const long userId = 14;
        ArrangeSync(userId);
        ArrangeIncomingWorkItem(MakeFields(title: "Brand new", workItemType: "User Story", commentCount: 4));
        _inboxItemRepository.GetExistingItemsByScopePrefixAsync(userId, ItemSource.Ado, ItemType.WorkItem, OrganizationScopePrefix, Arg.Any<IReadOnlyCollection<string>>())
            .Returns(new List<InboxItem>());
        IEnumerable<InboxItem>? added = null;
        await _inboxItemRepository.AddRangeAsync(Arg.Do<IEnumerable<InboxItem>>(items => added = items.ToList()));

        await _service.SyncWorkItemsAsync(userId);

        var created = Assert.Single(added!);
        Assert.Equal(4, created.CommentCount);
        Assert.Equal(ItemType.UserStory, created.Type);
        Assert.False(created.State.IsDone);
    }

    // -------------------------------------------------------------------------
    // SyncWorkItemsAsync — scope (area path) changes
    // -------------------------------------------------------------------------

    [Fact(DisplayName = "SyncWorkItemsAsync should update an existing work item's scope in place when it moves to another team")]
    public async Task SyncWorkItemsAsyncShouldUpdateScopeWhenWorkItemMovedAsync()
    {
        const long userId = 9;
        ArrangeSync(userId);
        ArrangeIncomingWorkItem(MakeFields(areaPath: "Alpha\\Backend\\Sync", changedAt: StoredActivityAt));
        var existing = ArrangeExistingWorkItem(userId);

        await _service.SyncWorkItemsAsync(userId);

        Assert.Equal($"{ProjectScope}/Backend", existing.Scope);
        await _inboxItemRepository.Received(1).SaveChangesAsync();
        await _inboxItemRepository.DidNotReceive().AddRangeAsync(Arg.Any<IEnumerable<InboxItem>>());
    }

    [Fact(DisplayName = "SyncWorkItemsAsync should drop the team from the scope when a work item moves to the project root")]
    public async Task SyncWorkItemsAsyncShouldUseProjectScopeWhenWorkItemMovedToRootAsync()
    {
        const long userId = 10;
        ArrangeSync(userId);
        ArrangeIncomingWorkItem(MakeFields(areaPath: Project, changedAt: StoredActivityAt));
        var existing = ArrangeExistingWorkItem(userId, scope: $"{ProjectScope}/Backend");

        await _service.SyncWorkItemsAsync(userId);

        Assert.Equal(ProjectScope, existing.Scope);
        await _inboxItemRepository.Received(1).SaveChangesAsync();
    }

    // -------------------------------------------------------------------------
    // SyncWorkItemsAsync — pull request search window
    // -------------------------------------------------------------------------

    [Fact(DisplayName = "SyncWorkItemsAsync should bound an incremental sync's pull request search to Active + recently-closed, never an unbounded full-history search")]
    public async Task SyncWorkItemsAsyncShouldBoundIncrementalPullRequestSearchAsync()
    {
        const long userId = 9;
        var lastSync = new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);
        ArrangeSync(userId, workItemIds: []);
        _inboxItemRepository.GetExistingItemsAsync(userId, ItemSource.Ado, ItemType.PR, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<IReadOnlyCollection<string>>())
            .Returns(new List<InboxItem>());

        // updatedSince set → incremental (non-initial) sync.
        await _service.SyncWorkItemsAsync(userId, updatedSince: lastSync);

        // Active is always searched unbounded (no closedSince).
        await _adoClient.Received().GetPullRequestsAsync(
            Pat, Organization, Project, AdoPullRequestSearchStatus.Active, Arg.Any<string?>(), Arg.Any<string?>(), closedSince: null, Arg.Any<CancellationToken>());

        // The "all statuses" search must be bounded to closed-since-last-sync — never an unbounded
        // full-history call — so an incremental sync doesn't re-fetch every PR ever closed.
        await _adoClient.Received().GetPullRequestsAsync(
            Pat, Organization, Project, AdoPullRequestSearchStatus.All, Arg.Any<string?>(), Arg.Any<string?>(), closedSince: lastSync, Arg.Any<CancellationToken>());
        await _adoClient.DidNotReceive().GetPullRequestsAsync(
            Pat, Organization, Project, AdoPullRequestSearchStatus.All, Arg.Any<string?>(), Arg.Any<string?>(), closedSince: null, Arg.Any<CancellationToken>());
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static AdoProfile CreateProfile(long userId) => new()
    {
        UserId = userId,
        Organization = Organization,
        AdoUserId = "ado-user-1",
        AdoEmail = UserEmail,
        AdoLogin = UserName,
        AccessToken = Pat,
        Status = DomainIntegrationStatus.Active
    };

    private static AdoIdentityRefDTO AssignedToJane() => new() { DisplayName = UserName, UniqueName = UserEmail };

    private static AdoWorkItemRelationDTO Relation(string rel, string url) => new() { Rel = rel, Url = url };

    private static string WorkItemApiUrl(int id, string organization = Organization) =>
        $"https://dev.azure.com/{organization}/_apis/wit/workItems/{id}";

    private static InboxItem CreateWorkItemInboxItem(long id) => new()
    {
        Id = id,
        InboxId = UserId,
        Type = ItemType.WorkItem,
        Scope = ProjectScope,
        ExternalId = WorkItemId.ToString()
    };

    /// <summary>Incoming work item fields assigned to the current user; every argument overrides one field.</summary>
    private static AdoWorkItemFieldsDTO MakeFields(
        string title = Title,
        string state = "Active",
        string? workItemType = null,
        string areaPath = Project,
        int? commentCount = null,
        DateTimeOffset? changedAt = null,
        AdoIdentityRefDTO? createdBy = null) => new()
    {
        Title = title,
        State = state,
        WorkItemType = workItemType,
        TeamProject = Project,
        AreaPath = areaPath,
        AssignedTo = AssignedToJane(),
        CreatedBy = createdBy,
        CommentCount = commentCount,
        ChangedDate = changedAt ?? IncomingChangedAt
    };

    private void ArrangeWorkItemDetail(AdoWorkItemDTO workItem) =>
        _adoClient.GetWorkItemDetailAsync(Pat, Organization, WorkItemId, Arg.Any<CancellationToken>()).Returns(workItem);

    /// <summary>Registers an active profile with one project and no pull requests; the project's work item query returns <paramref name="workItemIds"/> (default: just <see cref="WorkItemId"/>).</summary>
    private AdoProfile ArrangeSync(long userId, int[]? workItemIds = null)
    {
        var profile = CreateProfile(userId);
        _profileRepository.GetAllByUserIdAsync(userId).Returns(new List<AdoProfile> { profile });
        _adoClient.GetProjectsAsync(Pat, Organization, Arg.Any<CancellationToken>())
            .Returns([new AdoProjectDTO { Id = "proj-1", Name = Project }]);
        _adoClient.QueryWorkItemIdsAsync(Pat, Organization, Project, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(workItemIds ?? [WorkItemId]);
        _adoClient.GetWorkItemsBatchAsync(Pat, Organization, Project, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _adoClient.GetPullRequestsAsync(Pat, Organization, Project, Arg.Any<AdoPullRequestSearchStatus>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(new List<AdoPullRequestDTO>());
        return profile;
    }

    private void ArrangeIncomingWorkItem(AdoWorkItemFieldsDTO fields) =>
        _adoClient.GetWorkItemsBatchAsync(Pat, Organization, Project, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
            .Returns([new AdoWorkItemDTO { Id = WorkItemId, Fields = fields }]);

    /// <summary>Registers (and returns) the already-synced inbox row for <see cref="WorkItemId"/>.</summary>
    private InboxItem ArrangeExistingWorkItem(
        long userId,
        InboxReason reason = InboxReason.Assigned,
        string scope = ProjectScope,
        bool isDone = false,
        long commentCount = 0)
    {
        var existing = new InboxItem
        {
            InboxId = userId,
            Source = ItemSource.Ado,
            Type = ItemType.WorkItem,
            Scope = scope,
            ExternalId = WorkItemId.ToString(),
            Title = Title,
            Reason = reason,
            CommentCount = commentCount,
            ActivityAt = StoredActivityAt,
            State = new InboxItemState { IsDone = isDone, IsClosed = false }
        };
        _inboxItemRepository.GetExistingItemsByScopePrefixAsync(userId, ItemSource.Ado, ItemType.WorkItem, OrganizationScopePrefix, Arg.Any<IReadOnlyCollection<string>>())
            .Returns(new List<InboxItem> { existing });
        return existing;
    }

    private async Task<InboxItem> SyncExistingWorkItemAsync(long userId, AdoWorkItemFieldsDTO incoming, long storedCommentCount, bool startDone = true)
    {
        ArrangeSync(userId);
        ArrangeIncomingWorkItem(incoming);
        var existing = ArrangeExistingWorkItem(userId, isDone: startDone, commentCount: storedCommentCount);

        await _service.SyncWorkItemsAsync(userId);
        return existing;
    }
}
