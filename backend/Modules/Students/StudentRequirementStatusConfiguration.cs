using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TecNM.Residency.Students;

public class StudentRequirementStatusConfiguration : IEntityTypeConfiguration<StudentRequirementStatus>
{
    public void Configure(EntityTypeBuilder<StudentRequirementStatus> builder)
    {
        builder.ToTable("student_requirement_statuses");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id");
        builder.Property(s => s.StudentId).HasColumnName("student_id").IsRequired();
        builder.Property(s => s.RequirementId).HasColumnName("requirement_id").IsRequired();
        builder.Property(s => s.IsMet).HasColumnName("is_met").HasDefaultValue(false);
        builder.Property(s => s.Source).HasColumnName("source").HasMaxLength(30).HasDefaultValue("manual").IsRequired();
        builder.Property(s => s.VerifiedAt).HasColumnName("verified_at");
        builder.Property(s => s.VerifiedByEmail).HasColumnName("verified_by_email").HasMaxLength(150);
        builder.Property(s => s.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(s => s.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(s => s.IsVisible).HasColumnName("is_visible").HasDefaultValue(true);
        builder.Property(s => s.DisplayOrder).HasColumnName("display_order").HasDefaultValue(0);
        builder.Property(s => s.CreatedBy).HasColumnName("created_by");
        builder.Property(s => s.UpdatedBy).HasColumnName("updated_by");
        builder.Property(s => s.DeletedBy).HasColumnName("deleted_by");
        builder.Property(s => s.CreatedAt).HasColumnName("created_at");
        builder.Property(s => s.UpdatedAt).HasColumnName("updated_at");
        builder.Property(s => s.DeletedAt).HasColumnName("deleted_at");

        builder.HasIndex(s => new { s.StudentId, s.RequirementId }).IsUnique();

        builder.HasOne(s => s.Student)
            .WithMany(st => st.RequirementStatuses)
            .HasForeignKey(s => s.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Requirement)
            .WithMany(r => r.StudentStatuses)
            .HasForeignKey(s => s.RequirementId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
