using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TecNM.Residency.Notifications;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");

        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).HasColumnName("id");
        builder.Property(n => n.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        builder.Property(n => n.Description).HasColumnName("description").IsRequired();
        builder.Property(n => n.ExpiresAt).HasColumnName("expires_at").IsRequired();
        builder.Property(n => n.TargetRoles).HasColumnName("target_roles").HasMaxLength(255).IsRequired();
        builder.Property(n => n.CareerId).HasColumnName("career_id");
        builder.Property(n => n.ResidencyModality).HasColumnName("residency_modality").HasMaxLength(100);
        builder.Property(n => n.SenderEmail).HasColumnName("sender_email").HasMaxLength(150).IsRequired();
        builder.Property(n => n.Type).HasColumnName("type").HasMaxLength(50).IsRequired().HasDefaultValue("manual");

        builder.Property(n => n.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(n => n.IsVisible).HasColumnName("is_visible").HasDefaultValue(true);
        builder.Property(n => n.DisplayOrder).HasColumnName("display_order").HasDefaultValue(0);
        builder.Property(n => n.CreatedBy).HasColumnName("created_by");
        builder.Property(n => n.UpdatedBy).HasColumnName("updated_by");
        builder.Property(n => n.DeletedBy).HasColumnName("deleted_by");
        builder.Property(n => n.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.Property(n => n.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.Property(n => n.DeletedAt).HasColumnName("deleted_at");

        builder.Property(n => n.TargetEmail).HasColumnName("target_email").HasMaxLength(150);

        builder.HasOne(n => n.Career)
               .WithMany()
               .HasForeignKey(n => n.CareerId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(n => n.Reads)
               .WithOne(r => r.Notification)
               .HasForeignKey(r => r.NotificationId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => n.ExpiresAt);
        builder.HasIndex(n => n.Type);
    }
}

public class UserNotificationReadConfiguration : IEntityTypeConfiguration<UserNotificationRead>
{
    public void Configure(EntityTypeBuilder<UserNotificationRead> builder)
    {
        builder.ToTable("user_notification_reads");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id");
        builder.Property(r => r.NotificationId).HasColumnName("notification_id").IsRequired();
        builder.Property(r => r.UserEmail).HasColumnName("email").HasMaxLength(150).IsRequired();
        builder.Property(r => r.ReadAt).HasColumnName("read_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.Property(r => r.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(r => r.CreatedBy).HasColumnName("created_by").HasMaxLength(150);
        builder.Property(r => r.UpdatedBy).HasColumnName("updated_by").HasMaxLength(150);
        builder.Property(r => r.DeletedBy).HasColumnName("deleted_by").HasMaxLength(150);
        builder.Property(r => r.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.Property(r => r.UpdatedAt).HasColumnName("updated_at");
        builder.Property(r => r.DeletedAt).HasColumnName("deleted_at");

        builder.HasIndex(r => new { r.UserEmail, r.NotificationId }).IsUnique();
    }
}
