using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DevInbox.Web.Features.Identity.Domain;
using DevInbox.Web.Features.Sync.Domain;

namespace DevInbox.Web.Features.GitHub.Domain;

[Table("gh_profile")]
public class GitHubProfile : IntegrationProfile
{
    public GitHubProfile() => AuthMethod = IntegrationAuthMethod.OAuthApp;

    public long GitHubUserId { get; set; }

    public string GitHubLogin { get; set; } = null!;

    public string? AvatarUrl { get; set; }
}
