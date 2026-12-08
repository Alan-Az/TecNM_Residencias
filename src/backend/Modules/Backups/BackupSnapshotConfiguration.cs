using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TecNM.Residency.Backups;

public class BackupSnapshotConfiguration : IEntityTypeConfiguration<BackupSnapshot>
{
    public void Configure(EntityTypeBuilder<BackupSnapshot> builder)
    {
        builder.ToTable("backup_snapshots");

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("id").ValueGeneratedOnAdd();

        builder.Property(b => b.SnapshotType).HasColumnName("snapshot_type").HasMaxLength(32).IsRequired();
        builder.Property(b => b.TriggerSource).HasColumnName("trigger_source").HasMaxLength(24).IsRequired();
        builder.Property(b => b.Status).HasColumnName("status").HasMaxLength(24).IsRequired();
        builder.Property(b => b.FileName).HasColumnName("file_name").HasMaxLength(255);
        builder.Property(b => b.RelativePath).HasColumnName("relative_path").HasMaxLength(500);
        builder.Property(b => b.AttachmentsFileName).HasColumnName("attachments_file_name").HasMaxLength(255);
        builder.Property(b => b.BackupFormat).HasColumnName("backup_format").HasMaxLength(32);
        builder.Property(b => b.ParentSnapshotId).HasColumnName("parent_snapshot_id");
        builder.HasOne<BackupSnapshot>()
            .WithMany()
            .HasForeignKey(b => b.ParentSnapshotId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => b.ParentSnapshotId)
            .HasDatabaseName("ix_backup_snapshots_parent_snapshot_id")
            .HasFilter("parent_snapshot_id IS NOT NULL");
        builder.Property(b => b.SizeBytes).HasColumnName("size_bytes").HasDefaultValue(0L).IsRequired();
        builder.Property(b => b.Sha256Checksum).HasColumnName("sha256_checksum").HasMaxLength(64);
        builder.Property(b => b.DurationMs).HasColumnName("duration_ms").HasDefaultValue(0L).IsRequired();
        builder.Property(b => b.StartedAt).HasColumnName("started_at").IsRequired();
        builder.Property(b => b.CompletedAt).HasColumnName("completed_at");
        builder.Property(b => b.VerifiedAt).HasColumnName("verified_at");
        builder.Property(b => b.VerificationStatus).HasColumnName("verification_status").HasMaxLength(24);
        builder.Property(b => b.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(b => b.ErrorSummary).HasColumnName("error_summary").HasMaxLength(500);

        builder.Property(b => b.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(b => b.IsVisible).HasColumnName("is_visible").HasDefaultValue(true).IsRequired();
        builder.Property(b => b.DisplayOrder).HasColumnName("display_order").HasDefaultValue(0).IsRequired();
        builder.Property(b => b.CreatedBy).HasColumnName("created_by").HasMaxLength(150);
        builder.Property(b => b.UpdatedBy).HasColumnName("updated_by").HasMaxLength(150);
        builder.Property(b => b.DeletedBy).HasColumnName("deleted_by").HasMaxLength(150);
        builder.Property(b => b.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(b => b.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(b => b.DeletedAt).HasColumnName("deleted_at");

        builder.HasIndex(b => b.Status)
            .HasDatabaseName("ux_backup_snapshots_single_running")
            .IsUnique()
            .HasFilter("status = 'running' AND is_active = true");

        builder.HasIndex(b => b.IsActive).HasDatabaseName("ix_backup_snapshots_is_active");
        builder.HasIndex(b => b.StartedAt).HasDatabaseName("ix_backup_snapshots_started_at");
    }
}
