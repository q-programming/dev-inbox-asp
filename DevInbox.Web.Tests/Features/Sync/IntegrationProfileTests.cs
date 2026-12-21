using DevInbox.Web.Features.GitHub.Domain;
using DevInbox.Web.Features.Inbox.Domain;
using DevInbox.Web.Features.Sync.Domain;
using DevInbox.Web.Features.Sync.Mapper;

namespace DevInbox.Web.Tests.Features.Sync;

public class IntegrationProfileTests
{
    private static InboxItemChange Change(ItemChangeKind kind, bool closed) =>
        new(new InboxItem { State = new InboxItemState { IsClosed = closed } }, kind);

    [Fact(DisplayName = "RecordSync should count added, updated and closed items, counting closed only among updates")]
    public void RecordSyncShouldCountChanges()
    {
        var profile = new GitHubProfile();

        profile.RecordSync(
        [
            Change(ItemChangeKind.Created, closed: false),
            Change(ItemChangeKind.Created, closed: true),
            Change(ItemChangeKind.Updated, closed: false),
            Change(ItemChangeKind.Updated, closed: true),
            Change(ItemChangeKind.Updated, closed: true)
        ]);

        Assert.Equal(2, profile.LastSyncAdded);
        Assert.Equal(3, profile.LastSyncUpdated);
        Assert.Equal(2, profile.LastSyncClosed);
        Assert.Null(profile.LastSyncError);
        Assert.NotNull(profile.LastSyncAt);
    }

    [Fact(DisplayName = "RecordSync should overwrite a previous error and truncate an overlong one")]
    public void RecordSyncShouldOverwriteAndTruncateError()
    {
        var profile = new GitHubProfile();
        profile.RecordSync([], new string('x', 5000));
        Assert.Equal(2000, profile.LastSyncError!.Length);

        profile.RecordSync([]);
        Assert.Null(profile.LastSyncError);
    }

    [Fact(DisplayName = "ToSyncResult should return null until the profile has synced, then the stored counts and error")]
    public void ToSyncResultShouldMapStoredResult()
    {
        var profile = new GitHubProfile();
        Assert.Null(SyncMapper.ToSyncResult(profile));

        profile.RecordSync([Change(ItemChangeKind.Created, closed: false)], "boom");
        var dto = SyncMapper.ToSyncResult(profile)!;

        Assert.Equal(1, dto.Added);
        Assert.Equal(0, dto.Closed);
        Assert.Equal("boom", dto.Error);
    }
}
