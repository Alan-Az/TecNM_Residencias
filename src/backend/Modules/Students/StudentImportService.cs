using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Common.EmailVerification;
using TecNM.Residency.Common.Notifications;

namespace TecNM.Residency.Students;

public interface IStudentImportService
{
    Task<Result<BatchImportResultDto>> ImportExcelAsync(Microsoft.AspNetCore.Http.IFormFile file);
    Task<byte[]> GetExcelTemplateAsync();
}

public class StudentImportService : IStudentImportService
{
    private readonly AppDbContext _context;
    private readonly IRoleService _roleService;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailQueue _emailQueue;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly IEmailVerificationService _emailVerificationService;
    private readonly Microsoft.AspNetCore.Hosting.IWebHostEnvironment? _env;
    private readonly Microsoft.Extensions.Logging.ILogger<StudentImportService>? _logger;
    private readonly string _portalOrigin;

    public StudentImportService(
        AppDbContext context,
        IRoleService roleService,
        ICurrentUserService currentUser,
        IEmailQueue emailQueue,
        IEmailTemplateService emailTemplateService,
        IEmailVerificationService emailVerificationService,
        IConfiguration? configuration = null,
        Microsoft.AspNetCore.Hosting.IWebHostEnvironment? env = null,
        Microsoft.Extensions.Logging.ILogger<StudentImportService>? logger = null)
    {
        _context = context;
        _roleService = roleService;
        _currentUser = currentUser;
        _emailQueue = emailQueue;
        _emailTemplateService = emailTemplateService;
        _emailVerificationService = emailVerificationService;
        _portalOrigin = (configuration?["Portal:Origin"] ?? "http://localhost:5085").TrimEnd('/');
        _env = env;
        _logger = logger;
    }

    public async Task<byte[]> GetExcelTemplateAsync()
    {
        var contentRoot = _env?.ContentRootPath ?? Directory.GetCurrentDirectory();
        var filePath = Path.Combine(contentRoot, "uploads", "templates", "excel", "Plantilla_Alumnos.xlsx");
        if (!File.Exists(filePath) && _logger != null)
            ExcelTemplateSeeder.EnsureTemplatesExist(contentRoot, _logger);

        return await File.ReadAllBytesAsync(filePath);
    }

    public async Task<Result<BatchImportResultDto>> ImportExcelAsync(Microsoft.AspNetCore.Http.IFormFile file)
    {
        if (file == null || file.Length == 0)
            return Result<BatchImportResultDto>.Failure("Debe seleccionar un archivo Excel válido.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".xlsx" && ext != ".xls")
            return Result<BatchImportResultDto>.Failure("El archivo debe ser un documento Excel con extensión .xlsx o .xls.");

        var requiredColumns = new List<string> { "Matricula", "Apellidos", "Nombre", "Sexo", "Carrera", "Semestre", "Email" };
        var optionalColumns = new List<string> { "Actividades Complementarias", "Servicio Social", "Especiales" };

        using var stream = file.OpenReadStream();
        var (isValid, errorMessage, rows) = ExcelHelper.ParseExcelFile(stream, requiredColumns, optionalColumns);

        if (!isValid)
            return Result<BatchImportResultDto>.Failure(errorMessage ?? "Error de validación de encabezados en el archivo Excel.", 400);

        var result = new BatchImportResultDto { TotalRows = rows.Count };

        int rowNum = 1;
        foreach (var row in rows)
        {
            rowNum++;
            await ProcessImportRowAsync(row, rowNum, result);
        }

        return Result<BatchImportResultDto>.Success(result);
    }

    private async Task ProcessImportRowAsync(Dictionary<string, string> row, int rowNum, BatchImportResultDto result)
    {
        var controlNum = row.GetValueOrDefault("Matricula");
        var apellidosStr = row.GetValueOrDefault("Apellidos");
        var firstName = row.GetValueOrDefault("Nombre");
        var sexoStr = row.GetValueOrDefault("Sexo");
        var carreraStr = row.GetValueOrDefault("Carrera");
        var semestreStr = row.GetValueOrDefault("Semestre");
        var emailStr = row.GetValueOrDefault("Email");

        if (string.IsNullOrWhiteSpace(controlNum)) { AddRowError(result, $"Fila {rowNum}: La matrícula (N° de Control) es obligatoria."); return; }
        if (string.IsNullOrWhiteSpace(firstName)) { AddRowError(result, $"Fila {rowNum}: El nombre del estudiante es obligatorio."); return; }
        if (string.IsNullOrWhiteSpace(apellidosStr)) { AddRowError(result, $"Fila {rowNum}: Los apellidos del estudiante son obligatorios."); return; }
        if (string.IsNullOrWhiteSpace(sexoStr)) { AddRowError(result, $"Fila {rowNum}: El sexo/género del estudiante es obligatorio."); return; }

        if (string.IsNullOrWhiteSpace(carreraStr) || !long.TryParse(carreraStr.Trim(), out var careerId) || careerId < 1 || careerId > 7)
        {
            AddRowError(result, $"Fila {rowNum}: La columna Carrera debe contener únicamente un ID de carrera válido del 1 al 7 (1=INF, 2=IND, 3=MEC, 4=IER, 5=ELE, 6=IGE, 7=IME).");
            return;
        }

        if (string.IsNullOrWhiteSpace(semestreStr) || !int.TryParse(semestreStr.Trim(), out var parsedSem) || parsedSem < 1)
        {
            AddRowError(result, $"Fila {rowNum}: El semestre es obligatorio y debe ser un número entero mayor o igual a 1.");
            return;
        }

        if (string.IsNullOrWhiteSpace(emailStr)) { AddRowError(result, $"Fila {rowNum}: El correo institucional del estudiante es obligatorio."); return; }

        var cleanControlNum = StringSanitizer.SanitizeControlNumber(controlNum);
        var cleanFirstName = StringSanitizer.SanitizeText(firstName);
        var cleanApellidos = StringSanitizer.SanitizeText(apellidosStr);
        if (string.IsNullOrWhiteSpace(cleanControlNum)) { AddRowError(result, $"Fila {rowNum}: La matrícula (N° de Control) es obligatoria."); return; }
        if (string.IsNullOrWhiteSpace(cleanFirstName)) { AddRowError(result, $"Fila {rowNum}: El nombre del estudiante es obligatorio."); return; }
        if (string.IsNullOrWhiteSpace(cleanApellidos)) { AddRowError(result, $"Fila {rowNum}: Los apellidos del estudiante son obligatorios."); return; }

        var (lastName1, lastName2) = SplitSurnames(cleanApellidos);

        var emailVerification = await _emailVerificationService.ValidateAndVerifyEmailAsync(emailStr);
        if (!emailVerification.IsSuccess) { AddRowError(result, $"Fila {rowNum}: {emailVerification.ErrorMessage}"); return; }

        string cleanEmail = emailVerification.Data!;
        int? periodId = parsedSem;

        var compColPresent = HasRequirementColumnInFile(row, "Actividades Complementarias", "ActividadesComplementarias", "Complementarias", "ActComplementarias", "HasComplementaryActivities");
        var socColPresent = HasRequirementColumnInFile(row, "Servicio Social", "ServicioSocial", "HasSocialService");
        var specColPresent = HasRequirementColumnInFile(row, "Especiales", "Requisitos Especiales", "RequisitosEspeciales", "Cursos Especiales", "HasSpecialRequirements");
        var semesterColPresent = HasRequirementColumnInFile(row, "Semestre Requerido", "Semestre Verificado", "HasRequiredSemester");

        var semesterRaw = GetRequirementColumnValue(row, "Semestre Requerido", "Semestre Verificado", "HasRequiredSemester");
        var compRaw = GetRequirementColumnValue(row, "Actividades Complementarias", "ActividadesComplementarias", "Complementarias", "ActComplementarias", "HasComplementaryActivities");
        var socRaw = GetRequirementColumnValue(row, "Servicio Social", "ServicioSocial", "HasSocialService");
        var specRaw = GetRequirementColumnValue(row, "Especiales", "Requisitos Especiales", "RequisitosEspeciales", "Cursos Especiales", "HasSpecialRequirements");

        var (isSemesterValid, reqSemester) = TryParseRequirement(semesterRaw, false);
        var (isCompValid, reqComp) = TryParseRequirement(compRaw, false);
        var (isSocValid, reqSoc) = TryParseRequirement(socRaw, false);
        var (isSpecValid, reqSpec) = TryParseRequirement(specRaw, false);

        if (!isSemesterValid) { AddRowError(result, $"Fila {rowNum}: Semestre Requerido debe ser 1 (Sí) o 0 (No)."); return; }
        if (!isCompValid) { AddRowError(result, $"Fila {rowNum}: El valor '{compRaw}' en Actividades Complementarias no es válido. Debe ser 1 (Sí) o 0 (No)."); return; }
        if (!isSocValid) { AddRowError(result, $"Fila {rowNum}: El valor '{socRaw}' en Servicio Social no es válido. Debe ser 1 (Sí) o 0 (No)."); return; }
        if (!isSpecValid) { AddRowError(result, $"Fila {rowNum}: El valor '{specRaw}' en Especiales no es válido. Debe ser 1 (Sí) o 0 (No)."); return; }

        var existingStudent = await _context.Students
            .Include(st => st.RequirementStatuses).ThenInclude(rs => rs.Requirement)
            .FirstOrDefaultAsync(st => st.ControlNumber.ToUpper() == cleanControlNum);

        if (existingStudent != null)
        {
            existingStudent.FirstName = cleanFirstName;
            existingStudent.LastName = lastName1;
            existingStudent.LastName2 = lastName2;
            existingStudent.CareerId = careerId;
            existingStudent.AcademicPeriodId = periodId;
            existingStudent.IsActive = true;
            existingStudent.UpdatedAt = DateTime.UtcNow;
            existingStudent.UpdatedBy = _currentUser.Email;

            if (!string.Equals(existingStudent.Email, cleanEmail, StringComparison.OrdinalIgnoreCase))
            {
                var emailOwner = await _context.Students.AnyAsync(st => st.Email.ToLower() == cleanEmail && st.Id != existingStudent.Id);
                if (!emailOwner) existingStudent.Email = cleanEmail;
            }

            _context.Students.Update(existingStudent);
            await _context.SaveChangesAsync();

            await StudentService.UpsertStudentRequirementsAsync(
                _context, _currentUser, existingStudent, reqComp, reqSoc, reqSpec, reqSemester, "excel",
                compColPresent, socColPresent, specColPresent, semesterColPresent);
            await StudentService.CheckAndApplyAutoBlockAsync(_context, _currentUser, existingStudent);

            result.UpdatedCount++;
            result.SuccessCount++;
            return;
        }

        if (await StudentService.IsEmailInUseAsync(_context, cleanEmail))
        {
            result.SkippedCount++;
            result.Skipped.Add($"Fila {rowNum}: Omitida. Ya existe una cuenta asociada al correo '{cleanEmail}'.");
            return;
        }

        await _roleService.EnsureUserRoleAsync(cleanEmail, "student", _currentUser.UserId);

        var newStudent = new Student
        {
            Email = cleanEmail,
            ControlNumber = cleanControlNum,
            FirstName = cleanFirstName,
            LastName = lastName1,
            LastName2 = lastName2,
            CareerId = careerId,
            AcademicPeriodId = periodId,
            Gpa = 0.0m,
            IsActive = true,
            CreatedBy = _currentUser.Email
        };

        await _context.Students.AddAsync(newStudent);
        await _context.SaveChangesAsync();

        await StudentService.UpsertStudentRequirementsAsync(
            _context, _currentUser, newStudent,
            compColPresent && reqComp, socColPresent && reqSoc, specColPresent && reqSpec, semesterColPresent && reqSemester, "excel");
        await StudentService.CheckAndApplyAutoBlockAsync(_context, _currentUser, newStudent);

        result.CreatedCount++;
        result.SuccessCount++;

        var welcomeEmail = _emailTemplateService.BuildWelcomeEmail(
            $"{newStudent.FirstName} {lastName1}".Trim(),
            newStudent.ControlNumber,
            cleanEmail,
            $"{_portalOrigin}/auth/login");
        _emailQueue.Enqueue(welcomeEmail);
    }

    private static void AddRowError(BatchImportResultDto result, string error)
    {
        result.ErrorCount++;
        result.Errors.Add(error);
    }

    private static (string LastName1, string? LastName2) SplitSurnames(string cleanApellidos)
    {
        var parts = cleanApellidos.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => ("SN", null),
            1 => (parts[0], null),
            2 => (parts[0], parts[1]),
            _ => (string.Join(" ", parts.Take(parts.Length - 1)), parts.Last())
        };
    }

    private static (bool IsValid, bool Value) TryParseRequirement(string? rawValue, bool defaultValue = false)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return (true, defaultValue);
        var clean = rawValue.Trim().ToLowerInvariant()
            .Replace("í", "i").Replace("á", "a").Replace("é", "e").Replace("ó", "o").Replace("ú", "u");
        return clean switch
        {
            "1" or "1.0" or "si" or "s" or "true" or "verdadero" or "x" or "ok" or "cumple" or "liberado" or "aprobado" or "acreditado" => (true, true),
            "0" or "0.0" or "no" or "n" or "false" or "falso" => (true, false),
            _ => (false, false)
        };
    }

    private static string? GetRequirementColumnValue(Dictionary<string, string> row, params string[] possibleKeys)
    {
        foreach (var key in possibleKeys)
        {
            var normKey = ExcelHelper.NormalizeColumnName(key);
            foreach (var kvp in row)
            {
                if (ExcelHelper.NormalizeColumnName(kvp.Key) == normKey && !string.IsNullOrWhiteSpace(kvp.Value))
                    return kvp.Value;
            }
        }
        return null;
    }

    private static bool HasRequirementColumnInFile(Dictionary<string, string> row, params string[] possibleKeys)
    {
        foreach (var key in possibleKeys)
        {
            var normKey = ExcelHelper.NormalizeColumnName(key);
            foreach (var kvp in row)
            {
                if (ExcelHelper.NormalizeColumnName(kvp.Key) == normKey)
                    return true;
            }
        }
        return false;
    }
}
