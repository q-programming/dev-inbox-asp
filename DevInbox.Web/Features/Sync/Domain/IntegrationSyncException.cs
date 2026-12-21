namespace DevInbox.Web.Features.Sync.Domain;

/// <summary>
/// An integration could not complete its sync (token invalid, a project forbidden, provider error…).
/// Signalled instead of returning an empty list so <see cref="SyncService"/> can tell "nothing
/// changed" apart from "nothing was checked" — the latter must not advance the incremental sync
/// checkpoint, otherwise whatever changed in the meantime would never be picked up.
/// </summary>
/// <param name="message">What went wrong — safe to log, never contains tokens.</param>
/// <param name="partialItems">Changes already persisted before the failure, so notifications aren't lost.</param>
public class IntegrationSyncException(
    string message,
    IReadOnlyList<InboxItemChange>? partialItems = null,
    Exception? innerException = null)
    : Exception(message, innerException)
{
    public IReadOnlyList<InboxItemChange> PartialItems { get; } = partialItems ?? [];
}
