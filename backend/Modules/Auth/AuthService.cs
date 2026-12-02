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
    private readonly AppDbContext _context;
    private readonly JwtSettings _jwtSettings;

    public AuthService(IAuthRepository authRepository, AppDbContext context, IOptions<JwtSettings> jwtSettings)
    {
        _authRepository = authRepository;
        _context = context;
        _jwtSettings = jwtSettings.Value;
    }

    public async Task<Result<AuthTokenResponseDto>> CentralStudentLoginAsync(Guid centralId, string? googleEmail, string? microsoftEmail, Guid sessionId, DateTimeOffset sessionExpiresAt)
    {
        if (sessionId == Guid.Empty || sessionExpiresAt <= DateTimeOffset.UtcNow) return Result<AuthTokenResponseDto>.Failure("Sesión central inválida.", 403);
        if (centralId == Guid.Empty) return Result<AuthTokenResponseDto>.Failure("Identidad inválida.", 403);
        var emails = new[] { googleEmail, microsoftEmail }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim().ToLowerInvariant()).Distinct().ToArray();
        var linked = await _context.Students.Include(s => s.User).Include(s => s.Blocks).SingleOrDefaultAsync(s => s.LoginControlUserId == centralId);
        if (linked == null)
        {
            var users = await _context.Users.Where(u => emails.Contains(u.Email.ToLower())).Take(2).ToListAsync();
            if (users.Count != 1 || !users[0].IsActive)
                return Result<AuthTokenResponseDto>.Failure("No existe un usuario autorizado o su identidad requiere revisión.", 403);
            if (users[0].Role != UserRole.Student)
                return await CreateSessionAsync(users[0], centralId, sessionId, sessionExpiresAt);
        }
        var student = linked;
        if (student == null)
        {
            var matches = await _context.Students.Include(s => s.User).Include(s => s.Blocks)
                .Where(s => s.User != null && emails.Contains(s.User.Email.ToLower())).Take(2).ToListAsync();
            if (matches.Count != 1 || matches[0].LoginControlUserId != null)
                return Result<AuthTokenResponseDto>.Failure("No existe un alumno autorizado o su identidad requiere revisión.", 403);
            student = matches[0];
        }
        if (!student.IsActive || student.User == null || !student.User.IsActive || student.User.Role != UserRole.Student)
            return Result<AuthTokenResponseDto>.Failure("Alumno sin acceso autorizado.", 403);
        var pending = new List<string>();
        if (!student.HasComplementaryActivities) pending.Add("Actividades Complementarias");
        if (!student.HasSocialService) pending.Add("Servicio Social");
        if (!student.HasSpecialRequirements) pending.Add("Especiales");
        if (!student.HasRequiredSemester) pending.Add("Semestre requerido");
        if (pending.Count > 0) return Result<AuthTokenResponseDto>.Failure("Requisitos pendientes: " + string.Join(", ", pending), 403);
        var block = student.Blocks.FirstOrDefault(b => b.IsActive);
        if (block != null) return Result<AuthTokenResponseDto>.Failure(block.Reason, 403);
        if (student.LoginControlUserId == null)
        {
            student.LoginControlUserId = centralId;
            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateException) { return Result<AuthTokenResponseDto>.Failure("La identidad requiere revisión administrativa.", 409); }
        }
        return await CreateSessionAsync(student.User, centralId, sessionId, sessionExpiresAt);
    }

    private async Task<Result<AuthTokenResponseDto>> CreateSessionAsync(User user, Guid centralId, Guid sessionId, DateTimeOffset sessionExpiresAt)
    {
        if (user.Role == UserRole.Admin)
        {
            user.IsAdmin = true;
        }

        string? fullName = null;
        string? controlNumber = null;
        long? careerId = null;

        if (user.Role == UserRole.Student)
        {
            var student = await _context.Students
                .AsNoTracking()
                .Where(s => s.UserId == user.Id)
                .Select(s => new {
                    FullName = (s.FirstName + " " + s.LastName + (string.IsNullOrWhiteSpace(s.LastName2) ? "" : " " + s.LastName2)).Trim(),
                    s.ControlNumber,
                    s.CareerId,
                    s.HasComplementaryActivities,
                    s.HasSocialService,
                    s.HasSpecialRequirements,
                    Blocks = s.Blocks.Where(b => b.IsActive).Select(b => b.Reason).ToList()
                })
                .FirstOrDefaultAsync();

            if (student != null)
            {
                fullName = student.FullName;
                controlNumber = student.ControlNumber;
                careerId = student.CareerId;

                // Check for active block
                if (student.Blocks != null && student.Blocks.Count > 0)
                {
                    var blockReason = student.Blocks.First();
                    return Result<AuthTokenResponseDto>.Failure(blockReason, 403);
                }
            }
        }
        else if (user.Role == UserRole.Advisor)
        {
            var advisor = await _context.Advisors
                .AsNoTracking()
                .Where(a => a.UserId == user.Id)
                .Select(a => a.FullName)
                .FirstOrDefaultAsync();

            fullName = advisor;
        }
        else if (user.Role == UserRole.CareerHead)
        {
            var careerHead = await _context.CareerHeads
                .AsNoTracking()
                .Where(ch => ch.UserId == user.Id && ch.IsActive)
                .Select(ch => new { ch.FullName, ch.CareerId })
                .FirstOrDefaultAsync();

            if (careerHead != null)
            {
                fullName = careerHead.FullName;
                careerId = careerHead.CareerId;
            }
        }

        var coordinatorCareerIds = new List<long>();
        var coordinatorCareerNames = new List<string>();
        if (user.Role == UserRole.Coordinator)
        {
            var ucList = await _context.UserCareers
                .AsNoTracking()
                .Include(uc => uc.Career)
                .Where(uc => uc.UserId == user.Id && uc.IsActive)
                .ToListAsync();

            coordinatorCareerIds = ucList.Select(x => x.CareerId).ToList();
            coordinatorCareerNames = ucList.Select(x => x.Career != null ? x.Career.Name : "").Where(n => !string.IsNullOrEmpty(n)).ToList();

            if (coordinatorCareerIds.Any())
            {
                careerId = coordinatorCareerIds.First();
            }
            else if (user.CareerId.HasValue)
            {
                careerId = user.CareerId;
                coordinatorCareerIds.Add(user.CareerId.Value);
            }

            var composed = $"{user.FirstName} {user.LastName}".Trim();
            if (!string.IsNullOrWhiteSpace(composed))
            {
                fullName = composed;
            }
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            var fallbackName = $"{user.FirstName} {user.LastName} {user.LastName2}".Trim();
            if (!string.IsNullOrWhiteSpace(fallbackName))
            {
                fullName = fallbackName;
            }
        }

        long? advisorId = null;
        if (user.Role == UserRole.Advisor || user.Role == UserRole.CareerHead)
        {
            advisorId = await _context.Advisors
                .AsNoTracking()
                .Where(a => a.UserId == user.Id && a.IsActive)
                .Select(a => (long?)a.Id)
                .FirstOrDefaultAsync();
        }

        var permissions = await GetUserPermissionSlugsAsync(user);
        var now = DateTimeOffset.UtcNow;
        var configuredExpiry = now.AddMinutes(_jwtSettings.ExpirationMinutes);
        var expiresAt = sessionExpiresAt < configuredExpiry ? sessionExpiresAt : configuredExpiry;
        var expiresIn = (int)(expiresAt - now).TotalSeconds;
        if (expiresIn < 1) return Result<AuthTokenResponseDto>.Failure("La sesión central venció. Inicia sesión nuevamente.", 403);
        var token = GenerateJwtToken(user, permissions, centralId, sessionId, sessionExpiresAt, expiresAt, careerId, coordinatorCareerIds, advisorId);

        var roleCode = user.Role switch
        {
            UserRole.CareerHead => "jefecarrera",
            UserRole.Coordinator => "coordinadora",
            _ => user.Role.ToString().ToLowerInvariant()
        };

        var response = new AuthTokenResponseDto
        {
            Token = token,
            ExpiresIn = expiresIn,
            User = new UserResponseDto
            {
                Id = user.Id,
                Email = user.Email,
                FullName = fullName,
                ControlNumber = controlNumber,
                CareerId = careerId,
                AdvisorId = advisorId,
                CareerIds = coordinatorCareerIds,
                CareerNames = coordinatorCareerNames,
                Role = roleCode,
                IsActive = user.IsActive,
                IsAdmin = user.IsAdmin,
                Permissions = permissions
            }
        };

        return Result<AuthTokenResponseDto>.Success(response);
    }

    public async Task<Dictionary<long, string>> GetUserDisplayNamesByIdsAsync(List<long> userIds)
    {
        return await _authRepository.GetUserDisplayNamesByIdsAsync(userIds);
    }

    private async Task<List<string>> GetUserPermissionSlugsAsync(User user)
    {
        if (user.IsAdmin || user.Role == UserRole.Admin)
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

        var perms = await _context.UserRoles
            .Where(ur => ur.UserId == user.Id && ur.IsActive && ur.Role!.IsActive)
            .SelectMany(ur => ur.Role!.RolePermissions)
            .Where(rp => rp.IsActive && rp.Permission!.IsActive && rp.Permission!.Module!.IsActive)
            .Select(rp => rp.Permission!.Slug)
            .Distinct()
            .ToListAsync();

        if (perms.Count == 0)
        {
            var roleCode = user.Role switch
            {
                UserRole.CareerHead => "jefecarrera",
                UserRole.Coordinator => "coordinadora",
                _ => user.Role.ToString().ToLowerInvariant()
            };

            perms = await _context.RolePermissions
                .Where(rp => rp.Role != null && rp.Role.Code == roleCode && rp.Role.IsActive && rp.IsActive && rp.Permission!.IsActive && rp.Permission!.Module!.IsActive)
                .Select(rp => rp.Permission!.Slug)
                .Distinct()
                .ToListAsync();
        }

        if (user.Role == UserRole.CareerHead)
        {
            var advisorPerms = await _context.RolePermissions
                .Where(rp => rp.Role != null && rp.Role.Code == "advisor" && rp.Role.IsActive && rp.IsActive && rp.Permission!.IsActive && rp.Permission!.Module!.IsActive)
                .Select(rp => rp.Permission!.Slug)
                .Distinct()
                .ToListAsync();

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

    private string GenerateJwtToken(User user, List<string> permissions, Guid centralId, Guid sessionId, DateTimeOffset sessionExpiresAt, DateTimeOffset expiresAt, long? careerId = null, List<long>? careerIds = null, long? advisorId = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var roleCode = user.Role switch
        {
            UserRole.CareerHead => "jefecarrera",
            UserRole.Coordinator => "coordinadora",
            _ => user.Role.ToString().ToLowerInvariant()
        };

        var claimsList = new List<Claim>
        {
            new("central_user_id", centralId.ToString()),
            new("central_session_id", sessionId.ToString()),
            new("central_session_expires_at", sessionExpiresAt.ToUnixTimeSeconds().ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, roleCode),
            new("isAdmin", user.IsAdmin.ToString().ToLowerInvariant()),
            new("is_admin", user.IsAdmin.ToString().ToLowerInvariant())
        };

        if (user.Role == UserRole.CareerHead)
        {
            claimsList.Add(new Claim(ClaimTypes.Role, "careerhead"));
        }
        else if (user.Role == UserRole.Coordinator)
        {
            claimsList.Add(new Claim(ClaimTypes.Role, "coordinator"));
        }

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
        {
            claimsList.Add(new Claim("Permission", perm));
        }

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claimsList,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
