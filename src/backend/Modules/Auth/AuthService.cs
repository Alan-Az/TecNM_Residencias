using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

public class AuthService : IAuthService
{
    private readonly IAuthRepository _authRepository;
    private readonly JwtSettings _jwtSettings;

    public AuthService(IAuthRepository authRepository, IOptions<JwtSettings> jwtSettings)
    {
        _authRepository = authRepository;
        _jwtSettings = jwtSettings.Value;
    }

    public async Task<Result<AuthTokenResponseDto>> CentralStudentLoginAsync(
        Guid centralId,
        string? googleEmail,
        string? microsoftEmail,
        Guid sessionId,
        DateTimeOffset sessionExpiresAt,
        string? firstNames = null,
        string? paternalLastName = null,
        string? maternalLastName = null)
    {
        if (sessionId == Guid.Empty || sessionExpiresAt <= DateTimeOffset.UtcNow)
            return Result<AuthTokenResponseDto>.Failure("Sesión central inválida.", 403);

        if (centralId == Guid.Empty)
            return Result<AuthTokenResponseDto>.Failure("Identidad inválida.", 403);

        var emails = new[] { googleEmail, microsoftEmail }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim().ToLowerInvariant())
            .Distinct()
            .ToArray();

        // 1. Buscar asignación de rol staff/administrativo primero (por centralId o email)
        var roleAssignments = await _authRepository.GetActiveRoleAssignmentsAsync(centralId, emails);

        if (roleAssignments.Any(a => a.LoginControlUserId.HasValue && a.LoginControlUserId != centralId)
            || roleAssignments.Select(a => a.Email).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any()
            || (roleAssignments.Any(a => CareerHeadRole.IsCode(a.Role?.Code))
                && (roleAssignments.Count != 1 || roleAssignments.Any(a => a.IsAdmin))))
            return Result<AuthTokenResponseDto>.Failure("La identidad requiere revisión administrativa.", 403);

        var primaryAssignment = roleAssignments
            .OrderByDescending(ur => ur.IsAdmin || ur.Role!.Code == "admin")
            .FirstOrDefault();

        var resolvedRole = ResolveRoleEnum(primaryAssignment?.Role?.Code, primaryAssignment?.IsAdmin ?? false);

        // Si tiene rol distinto a Student, es personal/staff
        if (primaryAssignment != null && resolvedRole != UserRole.Student)
        {
            var identityEmail = primaryAssignment.Email;
            await SyncStaffIdentityAsync(identityEmail, centralId, firstNames, paternalLastName, maternalLastName);

            return await CreateStaffSessionAsync(
                identityEmail,
                primaryAssignment.Id,
                resolvedRole,
                primaryAssignment.IsAdmin || resolvedRole == UserRole.Admin,
                roleAssignments,
                centralId,
                sessionId,
                sessionExpiresAt,
                firstNames,
                paternalLastName,
                maternalLastName);
        }

        // 2. Verificar si es asesor o jefe de carrera registrado directamente sin UserRoles
        var advisorProfile = await _authRepository.GetActiveAdvisorByCentralIdOrEmailsAsync(centralId, emails);

        var careerHeadProfile = await _authRepository.GetActiveCareerHeadByCentralIdOrEmailsAsync(centralId, emails);

        if (careerHeadProfile?.LoginControlUserId is Guid linkedHead && linkedHead != centralId
            || advisorProfile?.LoginControlUserId is Guid linkedAdvisor && linkedAdvisor != centralId
            || (careerHeadProfile != null && advisorProfile != null
                && !string.Equals(careerHeadProfile.Email, advisorProfile.Email, StringComparison.OrdinalIgnoreCase)))
            return Result<AuthTokenResponseDto>.Failure("La identidad requiere revisión administrativa.", 403);

        if (careerHeadProfile != null)
        {
            await SyncStaffIdentityAsync(careerHeadProfile.Email, centralId, firstNames, paternalLastName, maternalLastName);
            return await CreateStaffSessionAsync(
                careerHeadProfile.Email,
                careerHeadProfile.Id,
                UserRole.CareerHead,
                false,
                roleAssignments,
                centralId,
                sessionId,
                sessionExpiresAt,
                firstNames,
                paternalLastName,
                maternalLastName);
        }

        if (advisorProfile != null)
        {
            await SyncStaffIdentityAsync(advisorProfile.Email, centralId, firstNames, paternalLastName, maternalLastName);
            return await CreateStaffSessionAsync(
                advisorProfile.Email,
                advisorProfile.Id,
                UserRole.Advisor,
                false,
                roleAssignments,
                centralId,
                sessionId,
                sessionExpiresAt,
                firstNames,
                paternalLastName,
                maternalLastName);
        }

        // 3. Flujo de Estudiante
        var student = await _authRepository.GetStudentForLoginByCentralIdAsync(centralId);

        if (student == null)
        {
            var matches = await _authRepository.GetStudentsForLoginByEmailsAsync(emails);

            if (matches.Count > 1 || (matches.Count == 1 && matches[0].LoginControlUserId != null))
                return Result<AuthTokenResponseDto>.Failure("No existe un usuario autorizado o su identidad requiere revisión.", 403);

            if (matches.Count == 1)
            {
                student = matches[0];
            }
            else
            {
                var primaryEmail = emails.FirstOrDefault();
                if (string.IsNullOrWhiteSpace(primaryEmail))
                    return Result<AuthTokenResponseDto>.Failure("Identidad inválida.", 403);

                student = await _authRepository.AutoRegisterStudentAsync(
                    centralId, primaryEmail, firstNames, paternalLastName, maternalLastName);

                if (student == null)
                    return Result<AuthTokenResponseDto>.Failure("No existe un usuario autorizado o su identidad requiere revisión.", 403);
            }
        }

        if (!student.IsActive)
            return Result<AuthTokenResponseDto>.Failure("Alumno sin acceso autorizado.", 403);

        // Validar requisitos normalizados en 3FN (student_requirement_statuses)
        var pending = new List<string>();
        if (!student.HasComplementaryActivities) pending.Add("Actividades Complementarias");
        if (!student.HasSocialService) pending.Add("Servicio Social");
        if (!student.HasSpecialRequirements) pending.Add("Especiales");
        if (!student.HasRequiredSemester) pending.Add("Semestre requerido");
        if (pending.Count > 0)
            return Result<AuthTokenResponseDto>.Failure("Requisitos pendientes: " + string.Join(", ", pending), 403);

        var block = student.Blocks.FirstOrDefault(b => b.IsActive);
        if (block != null)
            return Result<AuthTokenResponseDto>.Failure(block.Reason, 403);

        bool modified = false;
        if (student.LoginControlUserId == null)
        {
            student.LoginControlUserId = centralId;
            modified = true;
        }
        if (!string.IsNullOrWhiteSpace(firstNames) && student.FirstName != firstNames.Trim())
        {
            student.FirstName = firstNames.Trim();
            modified = true;
        }
        if (!string.IsNullOrWhiteSpace(paternalLastName) && student.LastName != paternalLastName.Trim())
        {
            student.LastName = paternalLastName.Trim();
            modified = true;
        }
        if (!string.IsNullOrWhiteSpace(maternalLastName) && student.LastName2 != maternalLastName.Trim())
        {
            student.LastName2 = maternalLastName.Trim();
            modified = true;
        }

        if (modified)
        {
            try
            {
                await _authRepository.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Result<AuthTokenResponseDto>.Failure("La identidad requiere revisión administrativa.", 409);
            }
        }

        var fullName = $"{student.FirstName} {student.LastName} {student.LastName2}".Trim();
        var permissions = await GetPermissionsForRoleAsync(student.Email, UserRole.Student, false, roleAssignments);

        return BuildTokenResult(
            id: student.Id,
            email: student.Email,
            fullName: fullName,
            controlNumber: student.ControlNumber,
            role: UserRole.Student,
            isAdmin: false,
            isActive: student.IsActive,
            permissions: permissions,
            centralId: centralId,
            sessionId: sessionId,
            sessionExpiresAt: sessionExpiresAt,
            careerId: student.CareerId);
    }

    public async Task<Dictionary<long, string>> GetUserDisplayNamesByIdsAsync(List<long> userIds)
    {
        return await _authRepository.GetUserDisplayNamesByIdsAsync(userIds);
    }

    private Task SyncStaffIdentityAsync(string email, Guid centralId, string? firstNames, string? paternalLastName, string? maternalLastName)
    {
        return _authRepository.SyncStaffIdentityAsync(email, centralId, firstNames, paternalLastName, maternalLastName);
    }

    private async Task<Result<AuthTokenResponseDto>> CreateStaffSessionAsync(
        string email,
        long entityId,
        UserRole role,
        bool isAdmin,
        List<UserRoleAssignment> roleAssignments,
        Guid centralId,
        Guid sessionId,
        DateTimeOffset sessionExpiresAt,
        string? firstNames,
        string? paternalLastName,
        string? maternalLastName)
    {
        var lower = email.Trim().ToLowerInvariant();
        string? fullName = $"{firstNames} {paternalLastName} {maternalLastName}".Trim();
        long? careerId = null;
        long? advisorId = null;
        var coordinatorCareerIds = new List<long>();
        var coordinatorCareerNames = new List<string>();

        if (role == UserRole.Advisor || role == UserRole.CareerHead)
        {
            var adv = await _authRepository.GetActiveAdvisorSummaryByEmailAsync(lower);
            if (adv != null)
            {
                advisorId = adv.Value.Id;
                if (string.IsNullOrWhiteSpace(fullName)) fullName = adv.Value.FullName;
            }
        }

        if (role == UserRole.CareerHead)
        {
            var ch = await _authRepository.GetActiveCareerHeadSummaryByEmailAsync(lower);
            if (ch != null)
            {
                careerId = ch.Value.CareerId;
                if (string.IsNullOrWhiteSpace(fullName)) fullName = ch.Value.FullName;
            }
        }

        if (role == UserRole.Coordinator)
        {
            var ucList = await _authRepository.GetActiveUserCareersByEmailAsync(lower);

            coordinatorCareerIds = ucList.Select(x => x.CareerId).ToList();
            coordinatorCareerNames = ucList.Select(x => x.Career != null ? x.Career.Name : "").Where(n => !string.IsNullOrEmpty(n)).ToList();
            if (coordinatorCareerIds.Any()) careerId = coordinatorCareerIds.First();
        }

        if (string.IsNullOrWhiteSpace(fullName)) fullName = email;

        var permissions = await GetPermissionsForRoleAsync(email, role, isAdmin, roleAssignments);

        return BuildTokenResult(
            id: entityId,
            email: email,
            fullName: fullName,
            controlNumber: null,
            role: role,
            isAdmin: isAdmin,
            isActive: true,
            permissions: permissions,
            centralId: centralId,
            sessionId: sessionId,
            sessionExpiresAt: sessionExpiresAt,
            careerId: careerId,
            careerIds: coordinatorCareerIds,
            careerNames: coordinatorCareerNames,
            advisorId: advisorId);
    }

    private async Task<List<string>> GetPermissionsForRoleAsync(string email, UserRole role, bool isAdmin, List<UserRoleAssignment> assignments)
    {
        if (isAdmin || role == UserRole.Admin)
        {
            return new List<string> {
                "projects", "projects.proposals", "projects.review", "projects.delete",
                "students", "students.read", "students.manage",
                "advisors", "advisors.read", "advisors.manage",
                "activities", "activities.schedule",
                "evaluations", "evaluations.advisories", "evaluations.grading",
                "documents", "documents.digital", "documents.manage",
                "admin", "admin.reports", "admin.roles"
            };
        }

        var roleIds = assignments.Select(a => a.RoleId).Distinct().ToList();
        var perms = new List<string>();

        if (roleIds.Count > 0)
        {
            perms = await _authRepository.GetActivePermissionSlugsByRoleIdsAsync(roleIds);
        }

        if (perms.Count == 0)
        {
            var roleCode = ToRoleCode(role);
            perms = await _authRepository.GetActivePermissionSlugsByRoleCodeAsync(roleCode);
        }

        if (role == UserRole.CareerHead)
        {
            var advisorPerms = await _authRepository.GetActivePermissionSlugsByRoleCodeAsync("advisor");

            if (advisorPerms.Count == 0)
            {
                advisorPerms = new List<string>
                {
                    "projects.advisor",
                    "activities.progress.validate",
                    "advisories.session.record",
                    "evaluations.grading",
                    "evaluations.grade.partial",
                    "evaluations.grade.final",
                    "evaluations.summary.view"
                };
            }

            perms = perms.Union(advisorPerms).Distinct().ToList();
        }

        return perms;
    }

    private Result<AuthTokenResponseDto> BuildTokenResult(
        long id,
        string email,
        string fullName,
        string? controlNumber,
        UserRole role,
        bool isAdmin,
        bool isActive,
        List<string> permissions,
        Guid centralId,
        Guid sessionId,
        DateTimeOffset sessionExpiresAt,
        long? careerId = null,
        List<long>? careerIds = null,
        List<string>? careerNames = null,
        long? advisorId = null)
    {
        var now = DateTimeOffset.UtcNow;
        var configuredExpiry = now.AddMinutes(_jwtSettings.ExpirationMinutes);
        var expiresAt = sessionExpiresAt < configuredExpiry ? sessionExpiresAt : configuredExpiry;
        var expiresIn = (int)(expiresAt - now).TotalSeconds;
        if (expiresIn < 1)
            return Result<AuthTokenResponseDto>.Failure("La sesión central venció. Inicia sesión nuevamente.", 403);

        var token = GenerateJwtToken(id, email, role, isAdmin, permissions, centralId, sessionId, sessionExpiresAt, expiresAt, careerId, careerIds, advisorId);

        var response = new AuthTokenResponseDto
        {
            Token = token,
            ExpiresIn = expiresIn,
            User = new UserResponseDto
            {
                Id = id,
                Email = email,
                FullName = fullName,
                ControlNumber = controlNumber,
                CareerId = careerId,
                AdvisorId = advisorId,
                CareerIds = careerIds ?? new List<long>(),
                CareerNames = careerNames ?? new List<string>(),
                Role = ToRoleCode(role),
                IsActive = isActive,
                IsAdmin = isAdmin,
                Permissions = permissions
            }
        };

        return Result<AuthTokenResponseDto>.Success(response);
    }

    private string GenerateJwtToken(
        long id,
        string email,
        UserRole role,
        bool isAdmin,
        List<string> permissions,
        Guid centralId,
        Guid sessionId,
        DateTimeOffset sessionExpiresAt,
        DateTimeOffset expiresAt,
        long? careerId = null,
        List<long>? careerIds = null,
        long? advisorId = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var roleCode = ToRoleCode(role);

        var claimsList = new List<Claim>
        {
            new("central_user_id", centralId.ToString()),
            new("central_session_id", sessionId.ToString()),
            new("central_session_expires_at", sessionExpiresAt.ToUnixTimeSeconds().ToString()),
            new(ClaimTypes.NameIdentifier, id.ToString()),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, roleCode),
            new("isAdmin", isAdmin.ToString().ToLowerInvariant()),
            new("is_admin", isAdmin.ToString().ToLowerInvariant())
        };

        if (role == UserRole.Coordinator)
            claimsList.Add(new Claim(ClaimTypes.Role, "coordinator"));

        if (advisorId.HasValue && advisorId.Value > 0)
        {
            claimsList.Add(new Claim("advisor_id", advisorId.Value.ToString()));
            claimsList.Add(new Claim("AdvisorId", advisorId.Value.ToString()));
        }

        if (careerIds != null && careerIds.Any())
        {
            var joined = string.Join(",", careerIds);
            claimsList.Add(new Claim("CareerIds", joined));
            claimsList.Add(new Claim("career_ids", joined));
            foreach (var cid in careerIds)
            {
                claimsList.Add(new Claim("career_id", cid.ToString()));
                claimsList.Add(new Claim("CareerId", cid.ToString()));
            }
        }
        else if (careerId.HasValue && careerId.Value > 0)
        {
            claimsList.Add(new Claim("career_id", careerId.Value.ToString()));
            claimsList.Add(new Claim("careerId", careerId.Value.ToString()));
            claimsList.Add(new Claim("CareerIds", careerId.Value.ToString()));
        }

        foreach (var perm in permissions)
            claimsList.Add(new Claim("Permission", perm));

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claimsList,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string ToRoleCode(UserRole role) => role switch
    {
        UserRole.CareerHead => "jefecarrera",
        UserRole.Coordinator => "coordinadora",
        _ => role.ToString().ToLowerInvariant()
    };

    private static UserRole ResolveRoleEnum(string? code, bool isAdmin)
    {
        if (isAdmin) return UserRole.Admin;
        return (code ?? "").Trim().ToLowerInvariant().Replace("_", "") switch
        {
            "admin" or "superadmin" => UserRole.Admin,
            "coordinadora" or "coordinador" or "coordinator" => UserRole.Coordinator,
            "jefecarrera" or "careerhead" => UserRole.CareerHead,
            "advisor" or "asesor" => UserRole.Advisor,
            "academico" or "academic" or "departmenthead" => UserRole.Academic,
            "vinculacion" => UserRole.Vinculacion,
            "director" => UserRole.Director,
            "student" or "estudiante" => UserRole.Student,
            _ => UserRole.Student
        };
    }
}
