using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>The webhooks and their messages (see <see cref="AccessDbContext"/>).</summary>
public partial class AccessDbContext
{
    /// <summary>The webhooks of the spaces.</summary>
    public DbSet<Webhook> Webhooks => Set<Webhook>();

    /// <summary>The webhooks' messages: those waiting and the last ones sent.</summary>
    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();

    /// <summary>
    /// Webhooks: listed by space, removed with it; the account that made one is set to null when deleted (a second
    /// root, no two paths to the table). Messages go with their webhook; those waiting are found by their due time.
    /// </summary>
    private static void ConfigureWebhooks(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Webhook>(entity =>
        {
            entity.ToTable("Webhooks");
            entity.Property(w => w.Name).HasMaxLength(Webhook.MaxNameLength).IsRequired();
            entity.Property(w => w.Url).HasMaxLength(Webhook.MaxUrlLength).IsRequired();
            entity.Property(w => w.Events).HasMaxLength(Webhook.MaxEventsLength).IsUnicode(false).IsRequired();
            entity.Property(w => w.SecretProtected).IsRequired();
            entity.Property(w => w.LastError).HasMaxLength(Webhook.MaxErrorLength);
            entity.HasIndex(w => w.TenantId);
            entity.HasIndex(w => w.CreatedBy);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(w => w.TenantId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(w => w.CreatedBy).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<WebhookDelivery>(entity =>
        {
            entity.ToTable("WebhookDeliveries");
            entity.Property(d => d.MessageId).HasMaxLength(40).IsUnicode(false).IsRequired();
            entity.Property(d => d.Event).HasMaxLength(32).IsUnicode(false).IsRequired();
            entity.Property(d => d.Body).HasMaxLength(WebhookDelivery.MaxBodyLength).IsRequired();
            entity.Property(d => d.State).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(d => d.Error).HasMaxLength(Webhook.MaxErrorLength);
            entity.HasIndex(d => new { d.WebhookId, d.Id });
            entity.HasIndex(d => new { d.State, d.NextAttempt });
            entity.HasOne<Webhook>().WithMany().HasForeignKey(d => d.WebhookId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
