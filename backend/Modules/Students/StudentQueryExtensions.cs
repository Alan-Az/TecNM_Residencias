using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

internal static class StudentQueryExtensions
{
    internal static async Task<bool> IsAccessibleToAsync(this AppDbContext context, ICurrentUserService currentUser, Student? student)
    {
        if (student == null) return false;

        if (currentUser.Role == UserRole.CareerHead && currentUser.CareerId.HasValue && student.CareerId != currentUser.CareerId.Value)
        {
            var myEmail = (currentUser.Email ?? "").ToLowerInvariant();
            return (student.AdvisorId.HasValue && await context.Advisors.AnyAsync(a => a.Email.ToLower() == myEmail && a.Id == student.AdvisorId.Value))
                || await context.Projects.AnyAsync(p => p.StudentId == student.Id && p.IsActive && context.Advisors.Any(a => a.Email.ToLower() == myEmail && a.Id == p.AdvisorId));
        }

        if (currentUser.Role == UserRole.Coordinator && !currentUser.CareerIds.Contains(student.CareerId))
            return false;

        return true;
    }

    internal static async Task<Student?> FindAccessibleStudentByIdAsync(this AppDbContext context, ICurrentUserService currentUser, long id)
    {
        var student = await context.Students
            .Include(s => s.Advisor)
            .Include(s => s.RequirementStatuses)
                .ThenInclude(rs => rs.Requirement)
            .FirstOrDefaultAsync(s => s.Id == id);

        return await context.IsAccessibleToAsync(currentUser, student) ? student : null;
    }

    internal static async Task<Student?> FindAccessibleStudentByEmailAsync(this AppDbContext context, ICurrentUserService currentUser, string email)
    {
        var clean = (email ?? "").Trim().ToLowerInvariant();
        var student = await context.Students
            .Include(s => s.Advisor)
            .Include(s => s.RequirementStatuses)
                .ThenInclude(rs => rs.Requirement)
            .FirstOrDefaultAsync(s => s.Email.ToLower() == clean);

        return await context.IsAccessibleToAsync(currentUser, student) ? student : null;
    }
}
