using DevInbox.Web.Features.GitHub.Client.DTO;
using DevInbox.Web.Features.GitHub.Mapper;
using DevInbox.Web.Infrastructure.OpenApi.Generated;

namespace DevInbox.Web.Tests.Features.GitHub.Mapper;

public class GitHubPullRequestMapperTests
{
    private readonly GitHubPullRequestMapper _mapper = new();

    [Fact(DisplayName = "ToDetail should keep only the latest review per reviewer")]
    public void ToDetailShouldKeepOnlyLatestReviewPerReviewer()
    {
        var t0 = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
        var node = BuildNode(
            Review("alice", "CHANGES_REQUESTED", t0),
            Review("bob", "APPROVED", t0.AddHours(1)),
            Review("alice", "APPROVED", t0.AddHours(2)));

        var detail = _mapper.ToDetail(node);

        Assert.Equal(2, detail.Reviewers.Count);
        var alice = Assert.Single(detail.Reviewers, r => r.Reviewer!.Login == "alice");
        Assert.Equal(ReviewState.Approved, alice.ReviewState);
        Assert.Equal(t0.AddHours(2), alice.ReviewedAt);
    }

    private static GitHubGraphQLPullRequestDetailNodeDTO BuildNode(params GitHubGraphQLReviewDTO[] reviews) => new()
    {
        Reviews = new GitHubGraphQLReviewConnectionDTO { Nodes = [.. reviews] }
    };

    private static GitHubGraphQLReviewDTO Review(string login, string state, DateTimeOffset submittedAt) => new()
    {
        State = state,
        SubmittedAt = submittedAt,
        Author = new GitHubGraphQLActorDTO { Login = login }
    };
}
