using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TecNM.Residency.Advisors;

public class AdvisorConfiguration : IEntityTypeConfiguration<Advisor>
{
    public void Configure(EntityTypeBuilder<Advisor> builder)
    {
        builder.ToTable("advisors");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(a => a.Email)
            .HasColumnName("email")
            .HasMaxLength(150)
            .IsRequired();

        builder.HasIndex(a => a.Email).IsUnique();

        builder.Property(a => a.LoginControlUserId)
            .HasColumnName("login_control_user_id");

        builder.HasIndex(a => a.LoginControlUserId)
            .IsUnique()
            .HasFilter("login_control_user_id IS NOT NULL");

        builder.Property(a => a.EmployeeCode)
            .HasColumnName("employee_code")
            .HasMaxLength(50);

        builder.HasIndex(a => a.EmployeeCode)
            .IsUnique()
            .HasFilter("employee_code IS NOT NULL");

        builder.Property(a => a.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(a => a.AdvisorType)
            .HasColumnName("advisor_type")
            .HasConversion<string>()
            .IsRequired();

        builder.Property(a => a.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(a => a.Title)
            .HasColumnName("title")
            .HasMaxLength(100);

        builder.Property(a => a.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true);

        builder.Property(a => a.IsVisible)
            .HasColumnName("is_visible")
            .HasDefaultValue(true);

        builder.Property(a => a.DisplayOrder)
            .HasColumnName("display_order")
            .HasDefaultValue(0);

        builder.Property(a => a.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(a => a.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(a => a.DeletedBy)
            .HasColumnName("deleted_by");

        builder.Property(a => a.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(a => a.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(a => a.DeletedAt)
            .HasColumnName("deleted_at");
    }
}
