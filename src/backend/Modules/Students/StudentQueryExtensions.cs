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
            return currentUser.AdvisorId.HasValue &&
                (student.AdvisorId == currentUser.AdvisorId
                    || await context.Projects.AnyAsync(p => p.StudentId == student.Id && p.IsActive && p.AdvisorId == currentUser.AdvisorId));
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

    internal static Task<Student?> FindCurrentStudentAsync(this AppDbContext context, ICurrentUserService currentUser)
    {
        if (!currentUser.IsInRole(UserRole.Student) || currentUser.UserId <= 0)
            return Task.FromResult<Student?>(null);

        return context.FindAccessibleStudentByIdAsync(currentUser, currentUser.UserId);
    }
}
