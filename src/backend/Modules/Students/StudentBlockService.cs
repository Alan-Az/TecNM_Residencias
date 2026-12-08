using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;

namespace TecNM.Residency.Students;

public interface IStudentBlockService
{
    Task<Result<bool>> BlockStudentAsync(long studentId, string reason);
    Task<Result<bool>> UnblockStudentAsync(long studentId);
    Task<Result<List<StudentBlock>>> GetBlockHistoryAsync(long studentId);
}

public class StudentBlockService : IStudentBlockService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public StudentBlockService(AppDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result<bool>> BlockStudentAsync(long studentId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Result<bool>.Failure("La razón del bloqueo es obligatoria.", 400);

        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, studentId);
        if (student is null)
            return Result<bool>.Failure("Estudiante no encontrado", 404);

        if (!_currentUser.IsInRole(UserRole.Admin))
            return Result<bool>.Failure("Solo administradores pueden bloquear manualmente.", 403);

        var existingBlock = await GetActiveBlockAsync(studentId);
        if (existingBlock != null)
            return Result<bool>.Failure("El estudiante ya tiene un bloqueo activo.", 400);

        await _context.StudentBlocks.AddAsync(new StudentBlock
        {
            StudentId = studentId,
            Reason = $"[Bloqueo manual] {reason}",
            BlockedByEmail = _currentUser.Email ?? "sistema@monclova.tecnm.mx",
            BlockedAt = DateTime.UtcNow,
            IsActive = true
        });
        await _context.SaveChangesAsync();
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> UnblockStudentAsync(long studentId)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, studentId);
        if (student is null)
            return Result<bool>.Failure("Estudiante no encontrado", 404);

        if (!_currentUser.IsInRole(UserRole.Admin))
            return Result<bool>.Failure("Solo administradores pueden desbloquear.", 403);

        var activeBlock = await GetActiveBlockAsync(studentId);
        if (activeBlock == null)
            return Result<bool>.Failure("El estudiante no tiene un bloqueo activo.", 400);

        activeBlock.IsActive = false;
        activeBlock.UnblockedAt = DateTime.UtcNow;
        activeBlock.UnblockedByEmail = _currentUser.Email ?? "sistema@monclova.tecnm.mx";

        _context.StudentBlocks.Update(activeBlock);
        await _context.SaveChangesAsync();
        return Result<bool>.Success(true);
    }

    public async Task<Result<List<StudentBlock>>> GetBlockHistoryAsync(long studentId)
    {
        var student = await _context.FindAccessibleStudentByIdAsync(_currentUser, studentId);
        if (student is null)
            return Result<List<StudentBlock>>.Failure("Estudiante no encontrado", 404);

        var history = await _context.StudentBlocks
            .Where(b => b.StudentId == studentId)
            .OrderByDescending(b => b.BlockedAt)
            .ToListAsync();
        return Result<List<StudentBlock>>.Success(history);
    }

    private Task<StudentBlock?> GetActiveBlockAsync(long studentId) =>
        _context.StudentBlocks
            .Where(b => b.StudentId == studentId && b.IsActive)
            .OrderByDescending(b => b.BlockedAt)
            .FirstOrDefaultAsync();
}
