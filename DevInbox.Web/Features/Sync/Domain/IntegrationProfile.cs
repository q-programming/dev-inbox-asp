using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DevInbox.Web.Features.Identity.Domain;

namespace DevInbox.Web.Features.Sync.Domain;

/// <summary>
/// State shared by every external-integration connection (GitHub, Azure DevOps): owner, credential,
/// token health and the outcome of the last sync. Not an entity itself (ignored in
/// <c>AppDbContext</c>) — like a JPA <c>@MappedSuperclass</c>, its columns are inlined into each
/// subclass's own table.
/// </summary>
public abstract class IntegrationProfile
{
    public long Id { get; set; }

    public long UserId { get; set; }

    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;

    [Column("access_token")]
    [MaxLength(512)]
    public string? AccessToken { get; set; }

    /// <summary>How the stored <see cref="AccessToken"/> was obtained — determines refresh behavior.</summary>
    public IntegrationAuthMethod AuthMethod { get; set; }

    /// <summary>
    /// Expiry date for a PAT-based token, as reported by the user at connect time. Null for
    /// OAuth-based tokens, which are refreshed automatically on every login.
    /// </summary>
    public DateTimeOffset? TokenExpiresAt { get; set; }

    /// <summary>
    /// Health of the stored token. Flipped to <see cref="IntegrationStatus.Invalid"/> when the
    /// provider rejects it with 401 — the user must reconnect. Not the same as "expired": expiry is
    /// a known future date (PAT only); invalid means the provider has already rejected the token.
    /// </summary>
    public IntegrationStatus Status { get; set; } = IntegrationStatus.Active;

    /// <summary>When the last sync attempt for this connection finished (successfully or not).</summary>
    public DateTimeOffset? LastSyncAt { get; set; }

    public int LastSyncAdded { get; set; }

    public int LastSyncUpdated { get; set; }

    /// <summary>Items that were closed by the last sync (a subset of the changes that were not newly created).</summary>
    public int LastSyncClosed { get; set; }

    /// <summary>Plain-text reason the last sync was incomplete or failed; null when it fully succeeded.</summary>
    [MaxLength(2000)]
    public string? LastSyncError { get; set; }

    /// <summary>Overwrites the last-sync outcome from the changes a sync produced (and the error, if it was incomplete).</summary>
    public void RecordSync(IReadOnlyCollection<InboxItemChange> changes, string? error = null)
    {
        LastSyncAt = DateTimeOffset.UtcNow;
        LastSyncAdded = changes.Count(c => c.Kind == ItemChangeKind.Created);
        LastSyncUpdated = changes.Count(c => c.Kind == ItemChangeKind.Updated);
        LastSyncClosed = changes.Count(c => c.Kind == ItemChangeKind.Updated && c.Item.State.IsClosed);
        LastSyncError = error is { Length: > 2000 } ? error[..2000] : error;
    }
}
