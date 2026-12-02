using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TecNM.Residency.Auth;

public class CareerHeadConfiguration : IEntityTypeConfiguration<CareerHead>
{
    public void Configure(EntityTypeBuilder<CareerHead> builder)
    {
        builder.ToTable("career_heads");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(c => c.Email)
            .HasColumnName("email")
            .HasMaxLength(150)
            .IsRequired();

        builder.HasIndex(c => c.Email)
            .IsUnique();

        builder.Property(c => c.LoginControlUserId)
            .HasColumnName("login_control_user_id");

        builder.HasIndex(c => c.LoginControlUserId)
            .IsUnique()
            .HasFilter("login_control_user_id IS NOT NULL");

        builder.Property(c => c.EmployeeCode)
            .HasColumnName("employee_code")
            .HasMaxLength(50);

        builder.Property(c => c.CareerId)
            .HasColumnName("career_id")
            .IsRequired();

        builder.Property(c => c.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(c => c.Title)
            .HasColumnName("title")
            .HasMaxLength(50);

        builder.Property(c => c.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true);

        builder.Property(c => c.IsVisible)
            .HasColumnName("is_visible")
            .HasDefaultValue(true);

        builder.Property(c => c.DisplayOrder)
            .HasColumnName("display_order")
            .HasDefaultValue(0);

        builder.Property(c => c.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(c => c.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(c => c.DeletedBy)
            .HasColumnName("deleted_by");

        builder.Property(c => c.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(c => c.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(c => c.DeletedAt)
            .HasColumnName("deleted_at");
    }
}
