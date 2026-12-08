using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Common;
using TecNM.Residency.Common.Notifications;
using TecNM.Residency.Common.Settings;

namespace TecNM.Residency.Students;

public interface IStudentPresentationLetterService
{
    Task<Result<int>> SendMassPresentationLettersAsync();
    Task<Result<bool>> SendPresentationLetterAsync(long studentId);
    Task<Result<byte[]>> GetPresentationLetterPdfAsync(long studentId);
}

public class StudentPresentationLetterService : IStudentPresentationLetterService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailQueue _emailQueue;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly ISystemSettingService _settingService;

    public StudentPresentationLetterService(
        AppDbContext context,
        ICurrentUserService currentUser,
        IEmailQueue emailQueue,
        IEmailTemplateService emailTemplateService,
        ISystemSettingService settingService)
    {
        _context = context;
        _currentUser = currentUser;
        _emailQueue = emailQueue;
        _emailTemplateService = emailTemplateService;
        _settingService = settingService;
    }

    public async Task<Result<int>> SendMassPresentationLettersAsync()
    {
        var unsentStudents = await _context.Students.Where(s => s.IsActive && !s.IsPresentationLetterSent).ToListAsync();
        if (unsentStudents.Count == 0)
            return Result<int>.Success(0);

        var activeTemplateHtml = await _settingService.GetPresentationLetterTemplateAsync();
        int sentCount = 0;

        foreach (var student in unsentStudents)
        {
            if (string.IsNullOrWhiteSpace(student.Email)) continue;

            var (studentName, careerName, companyName, pdfBytes) = await BuildPresentationLetterPdfAsync(student, activeTemplateHtml);
            var emailMsg = _emailTemplateService.BuildPresentationLetterEmail(
                studentName, student.ControlNumber, student.Email, careerName, companyName, pdfBytes);

            _emailQueue.Enqueue(emailMsg);

            student.IsPresentationLetterSent = true;
            student.PresentationLetterSentAt = DateTime.UtcNow;
            student.UpdatedAt = DateTime.UtcNow;
            student.UpdatedBy = _currentUser.Email;
            sentCount++;
        }

        await _context.SaveChangesAsync();
        return Result<int>.Success(sentCount);
    }

    public async Task<Result<bool>> SendPresentationLetterAsync(long studentId)
    {
        var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == studentId && s.IsActive);
        if (student is null)
            return Result<bool>.Failure("Estudiante no encontrado.", 404);

        if (string.IsNullOrWhiteSpace(student.Email))
            return Result<bool>.Failure("El estudiante no tiene un correo electrónico configurado.", 400);

        var activeTemplateHtml = await _settingService.GetPresentationLetterTemplateAsync();
        var (studentName, careerName, companyName, pdfBytes) = await BuildPresentationLetterPdfAsync(student, activeTemplateHtml);

        var emailMsg = _emailTemplateService.BuildPresentationLetterEmail(
            studentName, student.ControlNumber, student.Email, careerName, companyName, pdfBytes);
        _emailQueue.Enqueue(emailMsg);

        student.IsPresentationLetterSent = true;
        student.PresentationLetterSentAt = DateTime.UtcNow;
        student.UpdatedAt = DateTime.UtcNow;
        student.UpdatedBy = _currentUser.Email;

        await _context.SaveChangesAsync();
        return Result<bool>.Success(true);
    }

    public async Task<Result<byte[]>> GetPresentationLetterPdfAsync(long studentId)
    {
        var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == studentId && s.IsActive);
        if (student is null)
            return Result<byte[]>.Failure("Estudiante no encontrado.", 404);

        var activeTemplateHtml = await _settingService.GetPresentationLetterTemplateAsync();
        var (_, _, _, pdfBytes) = await BuildPresentationLetterPdfAsync(student, activeTemplateHtml);
        return Result<byte[]>.Success(pdfBytes);
    }

    private async Task<(string StudentName, string CareerName, string CompanyName, byte[] PdfBytes)> BuildPresentationLetterPdfAsync(
        Student student, string activeTemplateHtml)
    {
        var careerName = GetCareerNameById(student.CareerId);
        var studentName = $"{student.FirstName} {student.LastName} {student.LastName2}".Trim();
        var project = await _context.Projects.Include(p => p.Company).FirstOrDefaultAsync(p => p.StudentId == student.Id && p.IsActive);
        var companyName = project?.Company?.Name ?? "A QUIEN CORRESPONDA";

        var letterData = new PresentationLetterData
        {
            StudentFullName = studentName,
            ControlNumber = student.ControlNumber,
            CareerName = careerName,
            CompanyName = companyName,
            FolioNumber = $"TecNM-MON-VP-{DateTime.UtcNow.Year}-{student.ControlNumber}",
            IssueDate = DateTime.UtcNow
        };

        var pdfBytes = PresentationLetterPdfService.GeneratePresentationLetterPdf(letterData, activeTemplateHtml);
        return (studentName, careerName, companyName, pdfBytes);
    }

    private static string GetCareerNameById(long careerId) => careerId switch
    {
        1 => "Ingeniería Informática",
        2 => "Ingeniería Industrial",
        3 => "Ingeniería Mecatrónica",
        4 => "Ingeniería en Energías Renovables",
        5 => "Ingeniería Electrónica",
        6 => "Ingeniería en Gestión Empresarial",
        7 => "Ingeniería Mecánica",
        _ => "Ingeniería"
    };
}
