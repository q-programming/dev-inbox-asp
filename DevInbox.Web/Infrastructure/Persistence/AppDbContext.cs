using DevInbox.Web.Features.ADO.Domain;
using DevInbox.Web.Features.Audit.Domain;
using DevInbox.Web.Features.GitHub.Domain;
using DevInbox.Web.Features.Identity.Domain;
using DevInbox.Web.Features.Inbox.Domain;
using DevInbox.Web.Features.Notes.Domain;
using DevInbox.Web.Features.Settings.Domain;
using DevInbox.Web.Infrastructure.Security;
using DevInbox.Web.Features.Sync.Domain;

namespace DevInbox.Web.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, EncryptionService encryption) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<GitHubProfile> GitHubProfiles => Set<GitHubProfile>();
    public DbSet<Inbox> Inboxes => Set<Inbox>();
    public DbSet<InboxItem> InboxItems => Set<InboxItem>();
    public DbSet<InboxItemState> InboxItemStates => Set<InboxItemState>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<AdoProfile> AdoProfiles => Set<AdoProfile>();


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // PostgreSQL 9.x does not support IDENTITY columns — use serial (sequences) instead
        modelBuilder.UseSerialColumns();

        var encryptedString = new EncryptedStringConverter(encryption);
        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(user => user.Type).HasConversion<string>();
        });
        modelBuilder.Entity<UserSettings>(entity =>
        {
            entity.Property(setting => setting.Theme).HasConversion<string>();
            entity.Property(setting => setting.Density).HasConversion<string>();
        });
        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.Property(audit => audit.EventType).HasConversion<string>();
        });
        // Shared base for GitHub/ADO profiles — columns are inlined into each table, no own table.
        modelBuilder.Ignore<IntegrationProfile>();
        modelBuilder.Entity<GitHubProfile>(entity =>
        {
            entity.Property(profile => profile.AccessToken).HasConversion(encryptedString);
            entity.Property(profile => profile.AuthMethod).HasConversion<string>();
            entity.Property(profile => profile.Status).HasConversion<string>();
        });
        modelBuilder.Entity<AdoProfile>(entity =>
        {
            entity.Property(profile => profile.AccessToken).HasConversion(encryptedString);
            entity.Property(profile => profile.AuthMethod).HasConversion<string>();
            entity.Property(profile => profile.Status).HasConversion<string>();
            // One profile (and PAT) per organization per user — enforced at the app layer too, but
            // this catches any race between concurrent connect requests for the same organization.
            entity.HasIndex(profile => new { profile.UserId, profile.Organization }).IsUnique();
        });
        modelBuilder.Entity<Inbox>(entity =>
        {
            entity.Property(inbox => inbox.SyncStatus).HasConversion<string>();
        });
        modelBuilder.Entity<InboxItem>(entity =>
        {
            entity.Property(inbox => inbox.Type).HasConversion<string>();
            entity.Property(inbox => inbox.Source).HasConversion<string>();
            entity.Property(inbox => inbox.Reason).HasConversion<string>();
            entity.Property(inbox => inbox.Title).HasConversion(encryptedString);
            // Backstops the sync upsert logic's own in-memory dedup (see AdoService/GitHubService)
            // against any race — two concurrent syncs for the same user racing to insert the same
            // item would otherwise both pass the "does it already exist" check before either commits.
            entity.HasIndex(item => new { item.InboxId, item.Source, item.Type, Repository = item.Scope, item.ExternalId }).IsUnique();
        });
        modelBuilder.Entity<Note>(entity =>
        {
            // AttachedToInboxItemId needs this: there's no data-annotation equivalent for delete
            // behavior. Without it, the convention default (ClientSetNull) only nullifies the FK for
            // notes already loaded into the context — a bulk/untracked delete of the target InboxItem
            // (e.g. during resync) would otherwise hit a FK constraint violation instead of orphaning
            // the note gracefully.
            entity.HasOne(note => note.AttachedToInboxItem)
                .WithMany()
                .HasForeignKey(note => note.AttachedToInboxItemId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.Property(note => note.Title).HasConversion(encryptedString);
            entity.Property(note => note.Body).HasConversion(encryptedString);
        });

        base.OnModelCreating(modelBuilder);
    }
}
