using DevInbox.Web.Features.Inbox.Domain;

namespace DevInbox.Web.Tests.Features.Inbox;

public class ItemTypeExtensionsTests
{
    [Fact(DisplayName = "Expand should turn the WorkItem filter into every work item kind")]
    public void ExpandShouldCoverAllWorkItemKindsForWorkItem()
    {
        var types = ItemType.WorkItem.Expand();

        Assert.Equal(
            [ItemType.WorkItem, ItemType.Bug, ItemType.Task, ItemType.UserStory, ItemType.Feature, ItemType.Epic],
            types);
    }

    [Theory(DisplayName = "Expand should leave any other type untouched")]
    [InlineData(ItemType.PR)]
    [InlineData(ItemType.Issue)]
    [InlineData(ItemType.Note)]
    [InlineData(ItemType.Bug)]
    public void ExpandShouldReturnOnlyTheTypeItself(ItemType type)
    {
        Assert.Equal([type], type.Expand());
    }
}
