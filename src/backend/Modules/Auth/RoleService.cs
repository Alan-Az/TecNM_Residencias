using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Advisors;
using TecNM.Residency.Common;
using TecNM.Residency.Common.EmailVerification;
using TecNM.Residency.Students;

namespace TecNM.Residency.Auth;

public class RoleService : IRoleService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailVerificationService _emailVerificationService;

    public RoleService(
        AppDbContext context,
        ICurrentUserService currentUser,
        IEmailVerificationService emailVerificationService)
    {
        _context = context;
        _currentUser = currentUser;
        _emailVerificationService = emailVerificationService;
    }

    public async Task<Result<PaginatedResult<RoleResponseDto>>> GetPagedRolesAsync(PaginationQuery query, bool includeInactive = false)
    {
        var paged = await QueryPagedRolesAsync(query, includeInactive);
        var dtos = paged.Items.Select(MapRoleToDto);
        var result = PaginatedResult<RoleResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<RoleResponseDto>>.Success(result);
    }

    public async Task<Result<RoleResponseDto>> GetRoleByIdAsync(long id)
    {
        var role = await FindRoleByIdAsync(id);
        if (role == null)
            return Result<RoleResponseDto>.Failure("Rol no encontrado", 404);

        return Result<RoleResponseDto>.Success(MapRoleToDto(role));
    }

    public async Task<Result<RoleResponseDto>> CreateRoleAsync(CreateRoleDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            return Result<RoleResponseDto>.Failure("El código y el nombre del rol son obligatorios", 400);

        var code = CareerHeadRole.IsCode(dto.Code) ? "jefecarrera" : dto.Code.Trim().ToLowerInvariant();
        var existing = await _context.Roles
            .FirstOrDefaultAsync(r => r.Code.ToLower() == code.ToLower() && r.IsActive);
        if (existing != null)
            return Result<RoleResponseDto>.Failure("Ya existe un rol con ese código", 400);

        var role = new Role
        {
            Code = code,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            IsActive = true,
            IsVisible = true,
            DisplayOrder = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        var created = await PersistNewRoleAsync(role, dto.PermissionIds ?? new List<long>());
        return Result<RoleResponseDto>.Success(MapRoleToDto(created));
    }

    public async Task<Result<RoleResponseDto>> UpdateRoleAsync(long id, UpdateRoleDto dto)
    {
        var role = await FindRoleByIdAsync(id);
        if (role == null)
            return Result<RoleResponseDto>.Failure("Rol no encontrado", 404);

        if (string.IsNullOrWhiteSpace(dto.Name))
            return Result<RoleResponseDto>.Failure("El nombre del rol es obligatorio", 400);

        role.Name = dto.Name.Trim();
        role.Description = dto.Description?.Trim();
        role.UpdatedAt = DateTime.UtcNow;
        role.UpdatedBy = _currentUser.Email;

        var updated = await PersistUpdatedRoleAsync(role, dto.PermissionIds ?? new List<long>());
        return Result<RoleResponseDto>.Success(MapRoleToDto(updated));
    }

    public async Task<Result<bool>> SoftDeleteRoleAsync(long id)
    {
        var role = await FindRoleByIdAsync(id);
        if (role == null)
            return Result<bool>.Failure("Rol no encontrado", 404);

        role.IsActive = false;
        role.DeletedAt = DateTime.UtcNow;
        role.DeletedBy = null;
        role.UpdatedAt = DateTime.UtcNow;
        role.UpdatedBy = null;
        _context.Roles.Update(role);
        await _context.SaveChangesAsync();
        return Result<bool>.Success(true);
    }

    public async Task<Result<List<ModulePermissionsDto>>> GetModulesWithPermissionsAsync()
    {
        var modules = await _context.Modules
            .Include(m => m.Permissions)
            .Where(m => m.IsActive)
            .OrderBy(m => m.Name)
            .ToListAsync();
        var dtos = modules.Select(m => new ModulePermissionsDto
        {
            ModuleId = m.Id,
            ModuleName = m.Name,
            ModuleSlug = m.Slug,
            Permissions = m.Permissions.Where(p => p.IsActive).Select(p => new PermissionItemDto
            {
                Id = p.Id,
                ModuleId = p.ModuleId,
                ModuleName = m.Name,
                Name = p.Name,
                Slug = p.Slug
            }).ToList()
        }).ToList();

        return Result<List<ModulePermissionsDto>>.Success(dtos);
    }

    public async Task<Result<PaginatedResult<UserRoleManagementDto>>> GetUsersForManagementPagedAsync(PaginationQuery query, string? roleFilter, string? search, bool includeInactive = false, long? careerId = null)
    {
        var usersList = await BuildFederatedRecordsAsync(roleFilter, search, includeInactive);
        var dtos = new List<UserRoleManagementDto>();

        foreach (var u in usersList)
        {
            var dto = MapUserToDto(u);

            var student = await GetStudentByEmailAsync(u.Email);
            if (student != null)
            {
                dto.ControlNumber = student.ControlNumber ?? dto.ControlNumber;
                dto.FirstName = student.FirstName ?? dto.FirstName;
                dto.LastName = student.LastName ?? dto.LastName;
                dto.LastName2 = student.LastName2 ?? dto.LastName2;
                dto.CareerId = student.CareerId > 0 ? student.CareerId : dto.CareerId;
                dto.AcademicPeriodId = student.AcademicPeriodId;
            }

            var advisor = await GetAdvisorByEmailAsync(u.Email);
            if (advisor != null)
            {
                dto.FullName = advisor.FullName ?? dto.FullName;
                dto.Title = advisor.Title;
                dto.DepartmentId = advisor.DepartmentId;
                dto.AdvisorType = (int)advisor.AdvisorType;

                if (string.IsNullOrWhiteSpace(dto.FirstName) && !string.IsNullOrWhiteSpace(advisor.FullName))
                {
                    var parts = advisor.FullName.Trim().Split(' ', 2);
                    dto.FirstName = parts[0];
                    if (parts.Length > 1) dto.LastName = parts[1];
                }
            }

            var careerHead = await GetCareerHeadByEmailAsync(u.Email);
            if (careerHead != null)
            {
                dto.FullName = careerHead.FullName ?? dto.FullName;
                dto.Title = careerHead.Title;
                dto.CareerId = careerHead.CareerId > 0 ? careerHead.CareerId : dto.CareerId;

                if (string.IsNullOrWhiteSpace(dto.FirstName) && !string.IsNullOrWhiteSpace(careerHead.FullName))
                {
                    var parts = careerHead.FullName.Trim().Split(' ', 2);
                    dto.FirstName = parts[0];
                    if (parts.Length > 1) dto.LastName = parts[1];
                }
            }

            var effCareerId = dto.CareerId ?? dto.DepartmentId;
            if (effCareerId.HasValue && effCareerId.Value > 0)
            {
                dto.CareerName = GetCareerName(effCareerId.Value);
            }

            var userCareers = await GetUserCareerIdsAsync(u.Email);
            if (userCareers.Any())
            {
                dto.CareerIds = userCareers;
                dto.CareerNames = userCareers.Select(cid => GetCareerName(cid)).Where(n => !string.IsNullOrEmpty(n)).ToList();
                if (dto.Role == "coordinadora" || dto.Role == "coordinator" || !effCareerId.HasValue)
                {
                    dto.CareerName = string.Join(", ", dto.CareerNames);
                }
            }

            dtos.Add(dto);
        }

        if (careerId.HasValue && careerId.Value > 0)
        {
            dtos = dtos.Where(d =>
                (d.CareerId.HasValue && d.CareerId.Value == careerId.Value) ||
                (d.DepartmentId.HasValue && d.DepartmentId.Value == careerId.Value) ||
                (d.CareerIds != null && d.CareerIds.Contains(careerId.Value))
            ).ToList();
        }

        var isDesc = (query.SortDir ?? "").Equals("desc", StringComparison.OrdinalIgnoreCase);
        var sortBy = (query.SortBy ?? "Email").Trim();

        dtos = (sortBy.ToLowerInvariant() switch
        {
            "controlnumber" or "matricula" => isDesc
                ? dtos.OrderByDescending(d => d.ControlNumber ?? "").ThenBy(d => d.Email).ToList()
                : dtos.OrderBy(d => d.ControlNumber ?? "").ThenBy(d => d.Email).ToList(),

            "firstname" or "name" or "nombre" => isDesc
                ? dtos.OrderByDescending(d => $"{d.FirstName} {d.LastName}".Trim()).ThenBy(d => d.Email).ToList()
                : dtos.OrderBy(d => $"{d.FirstName} {d.LastName}".Trim()).ThenBy(d => d.Email).ToList(),

            "role" or "rol" => isDesc
                ? dtos.OrderByDescending(d => d.AssignedRoles.FirstOrDefault()?.Name ?? (d.IsAdmin ? "SuperAdministrador" : "Z")).ThenBy(d => d.Email).ToList()
                : dtos.OrderBy(d => d.AssignedRoles.FirstOrDefault()?.Name ?? (d.IsAdmin ? "SuperAdministrador" : "Z")).ThenBy(d => d.Email).ToList(),

            "createdat" => isDesc
                ? dtos.OrderByDescending(d => d.CreatedAt).ToList()
                : dtos.OrderBy(d => d.CreatedAt).ToList(),

            _ => isDesc
                ? dtos.OrderByDescending(d => d.Email).ToList()
                : dtos.OrderBy(d => d.Email).ToList()
        });

        var totalCount = dtos.Count;
        var pagedItems = dtos
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        var result = PaginatedResult<UserRoleManagementDto>.Create(
            pagedItems, totalCount, query.PageNumber, query.PageSize);
        return Result<PaginatedResult<UserRoleManagementDto>>.Success(result);
    }

    public async Task<Result<List<UserOptionDto>>> GetUserOptionsAsync()
    {
        var users = await GetUserOptionsInternalAsync();
        return Result<List<UserOptionDto>>.Success(users);
    }

    public async Task<Result<byte[]>> ExportRolesPdfAsync(string? search, string? sortBy, string? sortDir, bool includeInactive = false)
    {
        var roles = await GetAllRolesForExportAsync(search, sortBy, sortDir, includeInactive);
        var definition = new PdfTableDefinition
        {
            Title = "Catálogo de Roles y Permisos - TecNM Campus Monclova",
            Headers = new List<string> { "Código", "Nombre", "Descripción" },
            Rows = roles.Select(r => new List<string>
            {
                r.Code,
                r.Name,
                r.Description ?? string.Empty
            }).ToList()
        };

        return Result<byte[]>.Success(PdfExportService.GenerateTablePdf(definition));
    }

    public async Task<Result<byte[]>> ExportUsersPdfAsync(string? search, string? roleFilter, string? sortBy, string? sortDir, bool includeInactive = false)
    {
        var users = (await BuildFederatedRecordsAsync(roleFilter, search, includeInactive)).Take(1000).ToList();
        var definition = new PdfTableDefinition
        {
            Title = "Usuarios del Sistema - TecNM Campus Monclova",
            Headers = new List<string> { "ID", "Correo", "Rol(es) Asignado(s)", "SuperAdministrador" },
            Rows = users.Select(u => new List<string>
            {
                u.Id.ToString(),
                u.Email,
                string.Join(", ", u.UserRoles.Where(ur => ur.IsActive && ur.Role != null).Select(ur => ur.Role!.Name)),
                u.IsAdmin ? "Sí" : "No"
            }).ToList()
        };

        return Result<byte[]>.Success(PdfExportService.GenerateTablePdf(definition));
    }

    public async Task<Result<bool>> AssignUserRolesAsync(long userId, AssignUserRolesDto dto)
    {
        var distinctRoles = (dto.RoleIds ?? new List<long>()).Distinct().ToList();
        if (distinctRoles.Count > 1)
            return Result<bool>.Failure("Cada usuario solo puede tener un rol asignado.", 400);

        try
        {
            await using var transaction = await BeginUserWriteAsync();
            var success = await AssignUserRolesInternalAsync(userId, distinctRoles);
            if (!success) return Result<bool>.Failure("Usuario no encontrado o inactivo", 404);
            if (transaction != null) await transaction.CommitAsync();
            return Result<bool>.Success(true);
        }
        catch (RoleAssignmentException ex)
        {
            return Result<bool>.Failure(ex.Message, 400);
        }
    }

    public async Task<Result<bool>> ToggleUserAdminStatusAsync(long userId, ToggleAdminDto dto)
    {
        try
        {
            await using var transaction = await BeginUserWriteAsync();
            var success = await ToggleUserAdminStatusInternalAsync(userId, dto.IsAdmin);
            if (!success) return Result<bool>.Failure("Usuario no encontrado o inactivo", 404);
            if (transaction != null) await transaction.CommitAsync();
            return Result<bool>.Success(true);
        }
        catch (RoleAssignmentException ex)
        {
            return Result<bool>.Failure(ex.Message, 400);
        }
    }

    public async Task<Result<UserRoleManagementDto>> CreateUserAsync(CreateUserManagementDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Email))
            return Result<UserRoleManagementDto>.Failure("El correo es obligatorio", 400);

        dto.FirstName = StringSanitizer.SanitizeText(dto.FirstName);
        dto.LastName = StringSanitizer.SanitizeText(dto.LastName);
        dto.LastName2 = StringSanitizer.SanitizeText(dto.LastName2);
        dto.ControlNumber = StringSanitizer.SanitizeControlNumber(dto.ControlNumber);

        if (string.IsNullOrWhiteSpace(dto.FirstName) || string.IsNullOrWhiteSpace(dto.LastName) || string.IsNullOrWhiteSpace(dto.LastName2) || string.IsNullOrWhiteSpace(dto.ControlNumber))
            return Result<UserRoleManagementDto>.Failure("Todos los campos (Nombre, Apellido Paterno, Apellido Materno y Matrícula) son obligatorios para registrar un nuevo usuario", 400);

        var emailVerification = await _emailVerificationService.ValidateAndVerifyEmailAsync(dto.Email);
        if (!emailVerification.IsSuccess)
            return Result<UserRoleManagementDto>.Failure(emailVerification.ErrorMessage!, emailVerification.StatusCode ?? 400);

        var cleanEmail = emailVerification.Data!;

        if (dto.RoleId <= 0)
            return Result<UserRoleManagementDto>.Failure("Debe seleccionar un rol para el usuario", 400);

        var emailUsed = await IsEmailInUseAsync(cleanEmail);
        if (emailUsed)
            return Result<UserRoleManagementDto>.Failure("El correo electrónico ya se encuentra registrado.", 400);

        var selectedRole = await FindRoleByIdAsync(dto.RoleId);
        if (selectedRole == null)
            return Result<UserRoleManagementDto>.Failure("El rol seleccionado no existe", 404);

        var isSuperAdmin = selectedRole.Code.Equals("superadmin", StringComparison.OrdinalIgnoreCase) || selectedRole.Code.Equals("admin", StringComparison.OrdinalIgnoreCase);
        var baseUserRole = MapCodeToUserRole(selectedRole.Code);

        if (baseUserRole == UserRole.Student && !string.IsNullOrWhiteSpace(dto.ControlNumber))
        {
            var controlNumUsed = await IsControlNumberInUseAsync(dto.ControlNumber);
            if (controlNumUsed)
                return Result<UserRoleManagementDto>.Failure("El número de control ya se encuentra registrado.", 400);
        }

        try
        {
            await using var transaction = await BeginUserWriteAsync();
            var created = await CreateUserInternalAsync(cleanEmail, isSuperAdmin, new List<long> { dto.RoleId });

            var advisorFullName = dto.FullName;
            if (string.IsNullOrWhiteSpace(advisorFullName) && (!string.IsNullOrWhiteSpace(dto.FirstName) || !string.IsNullOrWhiteSpace(dto.LastName)))
            {
                advisorFullName = $"{dto.FirstName} {dto.LastName}".Trim();
            }

            if (baseUserRole == UserRole.Student)
            {
                await EnsureStudentProfileAsync(created.Email, dto.ControlNumber, dto.FirstName, dto.LastName, dto.LastName2, dto.CareerId, dto.AcademicPeriodId);
            }

            if (baseUserRole == UserRole.Advisor || baseUserRole == UserRole.Academic)
            {
                await EnsureAdvisorProfileAsync(created.Email, advisorFullName, dto.Title, dto.DepartmentId, dto.AdvisorType);
            }

            if (baseUserRole == UserRole.CareerHead)
            {
                await EnsureCareerHeadProfileAsync(created.Email, advisorFullName, dto.Title, dto.CareerId ?? 1, _currentUser.UserId, _currentUser.UserId);
            }

            await CleanupProfilesForEmailAsync(created.Email, baseUserRole);

            var responseDto = MapUserToDto(created);
            var createdStudent = await GetStudentByEmailAsync(created.Email);
            if (createdStudent != null)
            {
                responseDto.ControlNumber = createdStudent.ControlNumber;
                responseDto.FirstName = createdStudent.FirstName;
                responseDto.LastName = createdStudent.LastName;
                responseDto.LastName2 = createdStudent.LastName2;
                responseDto.CareerId = createdStudent.CareerId;
                responseDto.AcademicPeriodId = createdStudent.AcademicPeriodId;
            }
            var createdAdvisor = await GetAdvisorByEmailAsync(created.Email);
            if (createdAdvisor != null)
            {
                responseDto.FullName = createdAdvisor.FullName;
                responseDto.Title = createdAdvisor.Title;
                responseDto.DepartmentId = createdAdvisor.DepartmentId;
                responseDto.AdvisorType = (int)createdAdvisor.AdvisorType;

                if (string.IsNullOrWhiteSpace(responseDto.FirstName) && !string.IsNullOrWhiteSpace(createdAdvisor.FullName))
                {
                    var parts = createdAdvisor.FullName.Trim().Split(' ', 2);
                    responseDto.FirstName = parts[0];
                    if (parts.Length > 1) responseDto.LastName = parts[1];
                }
            }
            var createdCareerHead = await GetCareerHeadByEmailAsync(created.Email);
            if (createdCareerHead != null)
            {
                responseDto.FullName = createdCareerHead.FullName;
                responseDto.Title = createdCareerHead.Title;
                responseDto.CareerId = createdCareerHead.CareerId;

                if (string.IsNullOrWhiteSpace(responseDto.FirstName) && !string.IsNullOrWhiteSpace(createdCareerHead.FullName))
                {
                    var parts = createdCareerHead.FullName.Trim().Split(' ', 2);
                    responseDto.FirstName = parts[0];
                    if (parts.Length > 1) responseDto.LastName = parts[1];
                }
            }

            if (baseUserRole == UserRole.Coordinator || (dto.CareerIds != null && dto.CareerIds.Any()))
            {
                var cids = (dto.CareerIds != null && dto.CareerIds.Any())
                    ? dto.CareerIds
                    : (dto.CareerId.HasValue ? new List<long> { dto.CareerId.Value } : new List<long>());
                if (cids.Any())
                {
                    await SyncUserCareersAsync(created.Email, cids);
                    responseDto.CareerIds = cids;
                    responseDto.CareerNames = cids.Select(cid => GetCareerName(cid)).Where(n => !string.IsNullOrEmpty(n)).ToList();
                    responseDto.CareerName = string.Join(", ", responseDto.CareerNames);
                }
            }

            if (transaction != null) await transaction.CommitAsync();
            return Result<UserRoleManagementDto>.Success(responseDto);
        }
        catch (RoleAssignmentException ex)
        {
            return Result<UserRoleManagementDto>.Failure(ex.Message, 400);
        }
    }

    public async Task<Result<UserRoleManagementDto>> UpdateUserAsync(long userId, UpdateUserManagementDto dto)
    {
        var user = await GetUserByIdInternalAsync(userId);
        if (user == null)
            return Result<UserRoleManagementDto>.Failure("Usuario no encontrado", 404);

        var originalEmail = user.Email;
        if (!string.IsNullOrWhiteSpace(dto.Email) && !dto.Email.Trim().Equals(user.Email, StringComparison.OrdinalIgnoreCase))
        {
            var emailVerification = await _emailVerificationService.ValidateAndVerifyEmailAsync(dto.Email);
            if (!emailVerification.IsSuccess)
                return Result<UserRoleManagementDto>.Failure(emailVerification.ErrorMessage!, emailVerification.StatusCode ?? 400);

            var cleanEmail = emailVerification.Data!;
            var emailUsed = await IsEmailInUseAsync(cleanEmail, originalEmail);
            if (emailUsed)
                return Result<UserRoleManagementDto>.Failure("El correo electrónico ya se encuentra registrado por otro usuario.", 400);
            user.Email = cleanEmail;
        }

        if (user.Role == UserRole.Student && !string.IsNullOrWhiteSpace(dto.ControlNumber))
        {
            var cleanControlNum = StringSanitizer.SanitizeControlNumber(dto.ControlNumber);
            dto.ControlNumber = cleanControlNum;
            var controlNumUsed = await IsControlNumberInUseAsync(cleanControlNum, originalEmail);
            if (controlNumUsed)
                return Result<UserRoleManagementDto>.Failure("El número de control ya se encuentra registrado por otro estudiante.", 400);
        }

        dto.FirstName = StringSanitizer.SanitizeText(dto.FirstName);
        dto.LastName = StringSanitizer.SanitizeText(dto.LastName);
        dto.LastName2 = StringSanitizer.SanitizeText(dto.LastName2);

        if (dto.RoleId > 0)
        {
            var selectedRole = await FindRoleByIdAsync(dto.RoleId);
            if (selectedRole != null)
            {
                var isSuperAdmin = selectedRole.Code.Equals("superadmin", StringComparison.OrdinalIgnoreCase) || selectedRole.Code.Equals("admin", StringComparison.OrdinalIgnoreCase);
                user.IsAdmin = isSuperAdmin;
                user.Role = MapCodeToUserRole(selectedRole.Code);
            }
        }

        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = _currentUser.Email;

        try
        {
            await using var transaction = await BeginUserWriteAsync();
            var roleIdsList = dto.RoleId > 0 ? new List<long> { dto.RoleId } : user.UserRoles.Select(ur => ur.RoleId).ToList();
            var updated = await UpdateUserInternalAsync(userId, user.Email, user.IsAdmin, roleIdsList);

            var advisorFullName = dto.FullName;
            if (string.IsNullOrWhiteSpace(advisorFullName) && (!string.IsNullOrWhiteSpace(dto.FirstName) || !string.IsNullOrWhiteSpace(dto.LastName)))
            {
                advisorFullName = $"{dto.FirstName} {dto.LastName}".Trim();
            }

            if (updated.Role == UserRole.Student)
            {
                await EnsureStudentProfileAsync(updated.Email, dto.ControlNumber, dto.FirstName, dto.LastName, dto.LastName2, dto.CareerId, dto.AcademicPeriodId);
            }

            if (updated.Role == UserRole.Advisor || updated.Role == UserRole.Academic)
            {
                await EnsureAdvisorProfileAsync(updated.Email, advisorFullName, dto.Title, dto.DepartmentId, dto.AdvisorType);
            }

            if (updated.Role == UserRole.CareerHead)
            {
                await EnsureCareerHeadProfileAsync(updated.Email, advisorFullName, dto.Title, dto.CareerId ?? 0, _currentUser.UserId, _currentUser.UserId);
            }

            if (updated.Role == UserRole.Coordinator || dto.CareerIds != null)
            {
                var careersToSync = dto.CareerIds ?? (dto.CareerId.HasValue && dto.CareerId.Value > 0 ? new List<long> { dto.CareerId.Value } : new List<long>());
                await SyncUserCareersAsync(updated.Email, careersToSync);
            }

            await CleanupProfilesForEmailAsync(updated.Email, updated.Role, updated.UserRoles.FirstOrDefault()?.LoginControlUserId);

            var responseDto = MapUserToDto(updated);
            if (updated.Role == UserRole.Coordinator)
            {
                responseDto.CareerIds = await GetUserCareerIdsAsync(updated.Email);
            }
            var updatedStudent = await GetStudentByEmailAsync(updated.Email);
            if (updatedStudent != null)
            {
                responseDto.ControlNumber = updatedStudent.ControlNumber;
                responseDto.FirstName = updatedStudent.FirstName;
                responseDto.LastName = updatedStudent.LastName;
                responseDto.LastName2 = updatedStudent.LastName2;
                responseDto.CareerId = updatedStudent.CareerId;
                responseDto.AcademicPeriodId = updatedStudent.AcademicPeriodId;
            }
            var updatedAdvisor = await GetAdvisorByEmailAsync(updated.Email);
            if (updatedAdvisor != null)
            {
                responseDto.FullName = updatedAdvisor.FullName;
                responseDto.Title = updatedAdvisor.Title;
                responseDto.DepartmentId = updatedAdvisor.DepartmentId;
                responseDto.AdvisorType = (int)updatedAdvisor.AdvisorType;

                if (string.IsNullOrWhiteSpace(responseDto.FirstName) && !string.IsNullOrWhiteSpace(updatedAdvisor.FullName))
                {
                    var parts = updatedAdvisor.FullName.Trim().Split(' ', 2);
                    responseDto.FirstName = parts[0];
                    if (parts.Length > 1) responseDto.LastName = parts[1];
                }
            }
            var updatedCareerHead = await GetCareerHeadByEmailAsync(updated.Email);
            if (updatedCareerHead != null)
            {
                responseDto.FullName = updatedCareerHead.FullName;
                responseDto.Title = updatedCareerHead.Title;
                responseDto.CareerId = updatedCareerHead.CareerId;

                if (string.IsNullOrWhiteSpace(responseDto.FirstName) && !string.IsNullOrWhiteSpace(updatedCareerHead.FullName))
                {
                    var parts = updatedCareerHead.FullName.Trim().Split(' ', 2);
                    responseDto.FirstName = parts[0];
                    if (parts.Length > 1) responseDto.LastName = parts[1];
                }
            }

            if (transaction != null) await transaction.CommitAsync();
            return Result<UserRoleManagementDto>.Success(responseDto);
        }
        catch (RoleAssignmentException ex)
        {
            return Result<UserRoleManagementDto>.Failure(ex.Message, 400);
        }
    }

    private static UserRole MapCodeToUserRole(string code) => (code ?? "").ToLowerInvariant().Replace("_", "") switch
    {
        "estudiante" or "student" => UserRole.Student,
        "asesor" or "advisor" => UserRole.Advisor,
        "academico" or "academic" or "jefatura" or "departmenthead" => UserRole.Academic,
        "vinculacion" => UserRole.Vinculacion,
        "director" => UserRole.Director,
        "coordinadora" or "coordinator" => UserRole.Coordinator,
        "superadmin" or "admin" => UserRole.Admin,
        "jefecarrera" or "careerhead" => UserRole.CareerHead,
        _ => UserRole.Student
    };

    private static UserRoleManagementDto MapUserToDto(FederatedUserRecord u) => new UserRoleManagementDto
    {
        UserId = u.Id,
        Email = u.Email,
        Role = u.Role switch
        {
            UserRole.CareerHead => "jefecarrera",
            UserRole.Coordinator => "coordinadora",
            UserRole.Academic => "academico",
            _ => u.Role.ToString().ToLowerInvariant()
        },
        IsAdmin = u.IsAdmin,
        IsActive = u.IsActive,
        IsVisible = u.IsVisible,
        DisplayOrder = u.DisplayOrder,
        CreatedAt = u.CreatedAt,
        UpdatedAt = u.UpdatedAt,
        CreatedBy = u.CreatedBy,
        UpdatedBy = u.UpdatedBy,
        DeletedBy = u.DeletedBy,
        DeletedAt = u.DeletedAt,
        AssignedRoles = u.UserRoles
            .Where(ur => ur.IsActive && ur.Role != null && ur.Role.IsActive)
            .Select(ur => new RoleSummaryDto
            {
                Id = ur.Role!.Id,
                Code = ur.Role.Code,
                Name = ur.Role.Name
            }).ToList()
    };

    private static RoleResponseDto MapRoleToDto(Role role)
    {
        return new RoleResponseDto
        {
            Id = role.Id,
            Code = role.Code,
            Name = role.Name,
            Description = role.Description,
            IsActive = role.IsActive,
            IsVisible = role.IsVisible,
            DisplayOrder = role.DisplayOrder,
            CreatedAt = role.CreatedAt,
            UpdatedAt = role.UpdatedAt,
            CreatedBy = role.CreatedBy,
            UpdatedBy = role.UpdatedBy,
            DeletedBy = role.DeletedBy,
            DeletedAt = role.DeletedAt,
            Permissions = role.RolePermissions
                .Where(rp => rp.IsActive && rp.Permission != null && rp.Permission.IsActive)
                .Select(rp => new PermissionItemDto
                {
                    Id = rp.Permission!.Id,
                    ModuleId = rp.Permission.ModuleId,
                    ModuleName = rp.Permission.Module?.Name ?? string.Empty,
                    Name = rp.Permission.Name,
                    Slug = rp.Permission.Slug
                }).ToList()
        };
    }

    private static string GetCareerName(long id) => id switch
    {
        1 => "Ing. Informática",
        2 => "Ing. Industrial",
        3 => "Ing. Mecatrónica",
        4 => "Ing. en Energías Renovables",
        5 => "Ing. Electrónica",
        6 => "Ing. en Gestión Empresarial",
        7 => "Ing. Mecánica",
        _ => "General"
    };

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> BeginUserWriteAsync() =>
        _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable)
            : null;

    private async Task<PaginatedResult<Role>> QueryPagedRolesAsync(PaginationQuery query, bool includeInactive)
    {
        IQueryable<Role> q = _context.Roles
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                    .ThenInclude(p => p!.Module);

        if (!includeInactive)
            q = q.Where(r => r.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(r => r.Name.ToLower().Contains(term) || r.Code.ToLower().Contains(term));
        }

        q = q.ApplySort(query.SortBy, query.SortDir, new[] { "Name", "Code", "CreatedAt" }, "Name");
        return await q.ToPaginatedAsync(query.PageNumber, query.PageSize);
    }

    private async Task<Role?> FindRoleByIdAsync(long id) =>
        await _context.Roles
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                    .ThenInclude(p => p!.Module)
            .FirstOrDefaultAsync(r => r.Id == id && r.IsActive);

    private async Task<Role> PersistNewRoleAsync(Role role, List<long> permissionIds)
    {
        _context.Roles.Add(role);
        await _context.SaveChangesAsync();

        if (permissionIds.Count > 0)
        {
            var validPermissionIds = await _context.Permissions
                .Where(p => permissionIds.Contains(p.Id) && p.IsActive)
                .Select(p => p.Id)
                .ToListAsync();

            foreach (var permId in validPermissionIds)
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = permId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
        }

        return await FindRoleByIdAsync(role.Id) ?? role;
    }

    private async Task<Role> PersistUpdatedRoleAsync(Role role, List<long> permissionIds)
    {
        _context.Roles.Update(role);

        var existingRolePermissions = await _context.RolePermissions
            .Where(rp => rp.RoleId == role.Id)
            .ToListAsync();

        var existingByPermId = existingRolePermissions.ToDictionary(rp => rp.PermissionId);
        var validPermissionIds = permissionIds.Count > 0
            ? await _context.Permissions
                .Where(p => permissionIds.Contains(p.Id) && p.IsActive)
                .Select(p => p.Id)
                .ToListAsync()
            : new List<long>();
        var validSet = validPermissionIds.ToHashSet();

        foreach (var existingRp in existingRolePermissions.Where(rp => !validSet.Contains(rp.PermissionId)))
        {
            existingRp.IsActive = false;
            existingRp.DeletedAt = DateTime.UtcNow;
        }

        foreach (var permId in validPermissionIds)
        {
            if (existingByPermId.TryGetValue(permId, out var existingRp))
            {
                existingRp.IsActive = true;
                existingRp.DeletedAt = null;
                existingRp.DeletedBy = null;
            }
            else
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = permId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();
        return await FindRoleByIdAsync(role.Id) ?? role;
    }

    private async Task<List<FederatedUserRecord>> BuildFederatedRecordsAsync(string? roleFilter, string? search, bool includeInactive)
    {
        var assignments = await _context.UserRoles
            .Include(ur => ur.Role)
            .AsNoTracking()
            .ToListAsync();

        if (!includeInactive)
            assignments = assignments.Where(ur => ur.IsActive).ToList();

        var students = await _context.Students.AsNoTracking().ToListAsync();
        var advisors = await _context.Advisors.AsNoTracking().ToListAsync();
        var careerHeads = await _context.CareerHeads.AsNoTracking().ToListAsync();

        var studentByEmail = students.GroupBy(s => s.Email.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        var advisorByEmail = advisors.GroupBy(a => a.Email.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        var chByEmail = careerHeads.GroupBy(c => c.Email.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());

        var records = assignments
            .GroupBy(ur => ur.Email.ToLowerInvariant())
            .Select(g =>
            {
                var first = g.OrderBy(x => x.Id).First();
                var primaryRoleCode = g.OrderByDescending(x => x.IsAdmin || (x.Role?.Code == "admin")).FirstOrDefault()?.Role?.Code ?? "student";
                return new FederatedUserRecord
                {
                    Id = first.Id,
                    Email = first.Email,
                    Role = MapStringToUserRole(primaryRoleCode) ?? UserRole.Student,
                    IsAdmin = g.Any(x => x.IsAdmin || (x.Role?.Code == "admin")),
                    IsActive = g.Any(x => x.IsActive),
                    IsVisible = true,
                    DisplayOrder = 0,
                    CreatedAt = g.Min(x => x.CreatedAt),
                    UpdatedAt = g.Max(x => x.UpdatedAt),
                    CreatedBy = first.CreatedBy,
                    UpdatedBy = first.UpdatedBy,
                    DeletedBy = first.DeletedBy,
                    DeletedAt = first.DeletedAt,
                    UserRoles = g.ToList()
                };
            })
            .ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            records = records.Where(u =>
            {
                var emailKey = u.Email.ToLowerInvariant();
                if (emailKey.Contains(term)) return true;
                if (studentByEmail.TryGetValue(emailKey, out var st) &&
                    ($"{st.FirstName} {st.LastName} {st.LastName2}".ToLowerInvariant().Contains(term) || st.ControlNumber.ToLowerInvariant().Contains(term)))
                    return true;
                if (advisorByEmail.TryGetValue(emailKey, out var adv) && adv.FullName.ToLowerInvariant().Contains(term))
                    return true;
                if (chByEmail.TryGetValue(emailKey, out var ch) && ch.FullName.ToLowerInvariant().Contains(term))
                    return true;
                return false;
            }).ToList();
        }

        if (roleFilter == "with_role")
            records = records.Where(u => u.UserRoles.Any(ur => ur.IsActive)).ToList();
        else if (roleFilter == "without_role")
            records = records.Where(u => !u.UserRoles.Any(ur => ur.IsActive)).ToList();
        else if (!string.IsNullOrWhiteSpace(roleFilter) && roleFilter != "all")
        {
            var rf = roleFilter.Trim().ToLowerInvariant();
            var enumVal = MapStringToUserRole(rf);
            records = records.Where(u =>
                u.UserRoles.Any(ur => ur.IsActive && ur.Role != null && (ur.Role.Code.ToLower() == rf || ur.Role.Name.ToLower().Contains(rf)))
                || (enumVal.HasValue && u.Role == enumVal.Value)).ToList();
        }

        return records.OrderBy(r => r.Email).ToList();
    }

    private async Task<bool> AssignUserRolesInternalAsync(long userId, List<long> roleIds)
    {
        var distinctRoles = (roleIds ?? new List<long>()).Distinct().ToList();
        if (distinctRoles.Count > 1)
            throw new InvalidOperationException("Cada usuario solo puede tener un rol asignado.");

        var anchor = await _context.UserRoles.FindAsync(userId);
        if (anchor == null || !anchor.IsActive) return false;
        var rows = await _context.UserRoles.Include(r => r.Role).Where(r => r.Email.ToLower() == anchor.Email.ToLower()).ToListAsync();
        var isAdmin = rows.Any(r => r.IsActive && r.IsAdmin);
        var roles = await ValidateRolesAsync(distinctRoles, isAdmin);
        var wasCareerHead = rows.Any(r => r.IsActive && CareerHeadRole.IsCode(r.Role?.Code));
        if (wasCareerHead != roles.Any(r => CareerHeadRole.IsCode(r.Code)))
            throw new RoleAssignmentException("Usa la edición de usuario para cambiar el rol de jefe de carrera.");
        await ReplaceRolesAsync(rows, roles, anchor.Email, anchor.LoginControlUserId, isAdmin);
        await SetStudentProfileActiveForRoleAsync(anchor.Email, anchor.LoginControlUserId,
            !isAdmin && roles.Count == 1 && MapCodeToUserRole(roles[0].Code) == UserRole.Student);
        return true;
    }

    private async Task<List<Role>> ValidateRolesAsync(List<long> ids, bool isAdmin)
    {
        var roles = await _context.Roles.Where(r => r.IsActive && ids.Contains(r.Id)).ToListAsync();
        if (roles.Count != ids.Distinct().Count())
            throw new RoleAssignmentException("Uno de los roles seleccionados no existe o está inactivo.");
        if (roles.Any(r => CareerHeadRole.IsCode(r.Code)) && (roles.Count != 1 || isAdmin))
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        return roles;
    }

    private async Task ReplaceRolesAsync(List<UserRoleAssignment> rows, List<Role> roles, string email, Guid? centralId, bool isAdmin)
    {
        foreach (var row in rows)
        {
            row.Email = email;
            row.IsAdmin = isAdmin;
            if (row.IsActive && roles.All(r => r.Id != row.RoleId)) _context.UserRoles.Remove(row);
        }
        foreach (var role in roles)
        {
            var row = rows.FirstOrDefault(r => r.RoleId == role.Id);
            if (row == null)
            {
                row = new UserRoleAssignment { Email = email, RoleId = role.Id };
                _context.UserRoles.Add(row);
            }
            row.IsAdmin = isAdmin;
            row.LoginControlUserId ??= centralId;
            row.IsActive = true;
            row.DeletedAt = null;
            row.DeletedBy = null;
        }
        await _context.SaveChangesAsync();
    }

    private async Task<bool> ToggleUserAdminStatusInternalAsync(long userId, bool isAdmin)
    {
        var anchor = await _context.UserRoles.FindAsync(userId);
        if (anchor == null || !anchor.IsActive) return false;

        var lower = anchor.Email.Trim().ToLowerInvariant();
        var rows = await _context.UserRoles.Include(ur => ur.Role).Where(ur => ur.Email.ToLower() == lower).ToListAsync();
        if (isAdmin && rows.Any(r => r.IsActive && CareerHeadRole.IsCode(r.Role?.Code)))
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        foreach (var row in rows)
        {
            row.IsAdmin = isAdmin;
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedBy = null;
        }
        await _context.SaveChangesAsync();
        await SetStudentProfileActiveForRoleAsync(anchor.Email, anchor.LoginControlUserId,
            !isAdmin && rows.Any(r => r.IsActive && MapCodeToUserRole(r.Role?.Code ?? "") == UserRole.Student));
        return true;
    }

    private async Task<FederatedUserRecord?> GetUserByIdInternalAsync(long userId)
    {
        var anchor = await _context.UserRoles.AsNoTracking().FirstOrDefaultAsync(ur => ur.Id == userId);
        if (anchor == null) return null;

        var lower = anchor.Email.Trim().ToLowerInvariant();
        var rows = await _context.UserRoles
            .Include(ur => ur.Role)
            .AsNoTracking()
            .Where(ur => ur.Email.ToLower() == lower && ur.IsActive)
            .ToListAsync();

        if (rows.Count == 0) return null;

        var first = rows.OrderBy(x => x.Id).First();
        var primaryCode = rows.OrderByDescending(x => x.IsAdmin || (x.Role?.Code == "admin")).FirstOrDefault()?.Role?.Code ?? "student";

        return new FederatedUserRecord
        {
            Id = first.Id,
            Email = first.Email,
            Role = MapStringToUserRole(primaryCode) ?? UserRole.Student,
            IsAdmin = rows.Any(x => x.IsAdmin || (x.Role?.Code == "admin")),
            IsActive = true,
            CreatedAt = rows.Min(x => x.CreatedAt),
            UpdatedAt = rows.Max(x => x.UpdatedAt),
            UserRoles = rows
        };
    }

    private async Task<FederatedUserRecord> CreateUserInternalAsync(string email, bool isAdmin, List<long> roleIds)
    {
        var distinctRoles = (roleIds ?? new List<long>()).Distinct().ToList();
        if (distinctRoles.Count > 1)
            throw new InvalidOperationException("Cada usuario solo puede tener un rol asignado.");

        var cleanEmail = email.Trim().ToLowerInvariant();
        var roles = await ValidateRolesAsync(distinctRoles, isAdmin);
        var prior = await _context.UserRoles.Where(ur => ur.Email.ToLower() == cleanEmail).ToListAsync();
        if (prior.Any(r => r.IsActive)) throw new RoleAssignmentException("El correo electrónico ya se encuentra registrado.");
        await ReplaceRolesAsync(prior, roles, cleanEmail, null, isAdmin);
        var id = await _context.UserRoles.Where(r => r.Email.ToLower() == cleanEmail && r.IsActive).MinAsync(r => r.Id);
        return (await GetUserByIdInternalAsync(id))!;
    }

    private async Task<FederatedUserRecord> UpdateUserInternalAsync(long userId, string email, bool isAdmin, List<long> roleIds)
    {
        var anchor = await _context.UserRoles.FindAsync(userId);
        if (anchor == null || !anchor.IsActive) throw new RoleAssignmentException("Usuario no encontrado o inactivo.");
        var roles = await ValidateRolesAsync(roleIds, isAdmin);
        var oldEmail = anchor.Email.Trim().ToLowerInvariant();
        var cleanEmail = email.Trim().ToLowerInvariant();

        if (oldEmail != cleanEmail)
        {
            var st = await _context.Students.FirstOrDefaultAsync(s => s.Email.ToLower() == oldEmail);
            if (st != null) st.Email = cleanEmail;
            var adv = await _context.Advisors.FirstOrDefaultAsync(a => a.Email.ToLower() == oldEmail);
            if (adv != null) adv.Email = cleanEmail;
            var ch = await _context.CareerHeads.FirstOrDefaultAsync(c => c.Email.ToLower() == oldEmail);
            if (ch != null) ch.Email = cleanEmail;
            var ucs = await _context.UserCareers.Where(uc => uc.Email.ToLower() == oldEmail).ToListAsync();
            foreach (var uc in ucs) uc.Email = cleanEmail;
        }

        var existing = await _context.UserRoles.Where(ur => ur.Email.ToLower() == oldEmail).ToListAsync();
        await ReplaceRolesAsync(existing, roles, cleanEmail, anchor.LoginControlUserId, isAdmin);
        var id = await _context.UserRoles.Where(r => r.Email.ToLower() == cleanEmail && r.IsActive).MinAsync(r => r.Id);
        return (await GetUserByIdInternalAsync(id))!;
    }

    private async Task<Student?> GetStudentByEmailAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.Students.FirstOrDefaultAsync(s => s.Email.ToLower() == lower && s.IsActive);
    }

    private async Task<Advisor?> GetAdvisorByEmailAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.Advisors.FirstOrDefaultAsync(a => a.Email.ToLower() == lower && a.IsActive);
    }

    private async Task<CareerHead?> GetCareerHeadByEmailAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.CareerHeads.FirstOrDefaultAsync(c => c.Email.ToLower() == lower && c.IsActive);
    }

    private async Task<bool> IsEmailInUseAsync(string email, string? excludeEmail = null)
    {
        var cleanEmail = (email ?? "").Trim().ToLowerInvariant();
        var cleanExclude = excludeEmail?.Trim().ToLowerInvariant();
        if (cleanExclude != null && cleanEmail == cleanExclude) return false;

        return await _context.UserRoles.AnyAsync(ur => ur.Email.ToLower() == cleanEmail && ur.IsActive)
            || await _context.Students.AnyAsync(s => s.Email.ToLower() == cleanEmail && s.IsActive)
            || await _context.Advisors.AnyAsync(a => a.Email.ToLower() == cleanEmail && a.IsActive)
            || await _context.CareerHeads.AnyAsync(c => c.Email.ToLower() == cleanEmail && c.IsActive);
    }

    private async Task<bool> IsControlNumberInUseAsync(string controlNumber, string? excludeEmail = null)
    {
        var cleanControlNum = StringSanitizer.SanitizeControlNumber(controlNumber);
        if (string.IsNullOrEmpty(cleanControlNum)) return false;
        var cleanExclude = excludeEmail?.Trim().ToLowerInvariant();
        return await _context.Students.AnyAsync(s => s.ControlNumber.ToUpper() == cleanControlNum && (cleanExclude == null || s.Email.ToLower() != cleanExclude));
    }

    public async Task EnsureUserRoleAsync(string email, string roleCode, long performedByUserId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(lower)) return;

        var existing = await _context.UserRoles.FirstOrDefaultAsync(ur => ur.Email.ToLower() == lower);
        if (existing != null) return;

        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Code.ToLower() == roleCode.ToLower() && r.IsActive);
        if (role == null) return;

        var assignments = await _context.UserRoles.Include(r => r.Role).Where(r => r.Email.ToLower() == lower).ToListAsync();
        if (assignments.Any(r => r.IsActive && CareerHeadRole.IsCode(r.Role?.Code)))
        {
            if (role.Code is "advisor" or "asesor" || CareerHeadRole.IsCode(role.Code)) return;
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        }
        if (CareerHeadRole.IsCode(role.Code) && assignments.Any(r => r.IsActive))
            throw new RoleAssignmentException(CareerHeadRole.Conflict);
        existing = assignments.FirstOrDefault(r => r.RoleId == role.Id);
        if (existing != null)
        {
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                existing.DeletedBy = null;
                existing.DeletedAt = null;
                await _context.SaveChangesAsync();
            }
            return;
        }
        _context.UserRoles.Add(new UserRoleAssignment
        {
            Email = lower,
            RoleId = role.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CreatedBy = null
        });
        await _context.SaveChangesAsync();
    }

    private async Task<List<UserOptionDto>> GetUserOptionsInternalAsync()
    {
        var advisorEmails = await _context.Advisors.Select(a => a.Email.ToLower()).ToListAsync();
        return await _context.UserRoles
            .Where(ur => ur.IsActive && !advisorEmails.Contains(ur.Email.ToLower()))
            .GroupBy(ur => ur.Email.ToLower())
            .Select(g => new UserOptionDto { Id = g.Min(x => x.Id), Email = g.Key })
            .OrderBy(u => u.Email)
            .ToListAsync();
    }

    private async Task<List<Role>> GetAllRolesForExportAsync(string? search, string? sortBy, string? sortDir, bool includeInactive)
    {
        IQueryable<Role> q = _context.Roles.AsNoTracking();

        if (!includeInactive)
            q = q.Where(r => r.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(r => r.Name.ToLower().Contains(term) || r.Code.ToLower().Contains(term));
        }

        q = q.ApplySort(sortBy, sortDir, new[] { "Name", "Code", "CreatedAt" }, "Name");
        return await q.Take(1000).ToListAsync();
    }

    private async Task EnsureStudentProfileAsync(string email, string? controlNum, string? firstName, string? lastName, string? lastName2, long? careerId, int? academicPeriodId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existingStudent = await _context.Students.FirstOrDefaultAsync(s => s.Email.ToLower() == lower);
        var namePart = StringSanitizer.SanitizeEmail(email).Split('@')[0];
        var finalControlNum = !string.IsNullOrWhiteSpace(controlNum)
            ? StringSanitizer.SanitizeControlNumber(controlNum)
            : ("26" + Math.Abs(lower.GetHashCode() % 1000000).ToString("D6"));

        if (existingStudent == null)
        {
            _context.Students.Add(new Student
            {
                Email = lower,
                ControlNumber = finalControlNum,
                FirstName = !string.IsNullOrWhiteSpace(firstName) ? StringSanitizer.SanitizeText(firstName) : namePart,
                LastName = !string.IsNullOrWhiteSpace(lastName) ? StringSanitizer.SanitizeText(lastName) : "Alumno",
                LastName2 = string.IsNullOrWhiteSpace(lastName2) ? null : StringSanitizer.SanitizeText(lastName2),
                CareerId = careerId > 0 ? careerId.Value : 1,
                AcademicPeriodId = academicPeriodId,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
        }
        else
        {
            existingStudent.IsActive = true;
            existingStudent.IsVisible = true;
            existingStudent.DeletedAt = null;
            existingStudent.DeletedBy = null;
            if (!string.IsNullOrWhiteSpace(controlNum)) existingStudent.ControlNumber = StringSanitizer.SanitizeControlNumber(controlNum);
            if (!string.IsNullOrWhiteSpace(firstName)) existingStudent.FirstName = StringSanitizer.SanitizeText(firstName);
            if (!string.IsNullOrWhiteSpace(lastName)) existingStudent.LastName = StringSanitizer.SanitizeText(lastName);
            if (lastName2 != null) existingStudent.LastName2 = string.IsNullOrWhiteSpace(lastName2) ? null : StringSanitizer.SanitizeText(lastName2);
            if (academicPeriodId.HasValue) existingStudent.AcademicPeriodId = academicPeriodId.Value;
            if (careerId > 0) existingStudent.CareerId = careerId.Value;
            existingStudent.UpdatedAt = DateTime.UtcNow;
            existingStudent.UpdatedBy = null;
            _context.Students.Update(existingStudent);
        }
        await _context.SaveChangesAsync();
    }

    private async Task EnsureAdvisorProfileAsync(string email, string? fullName, string? title, long? departmentId, int? advisorType)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existingAdvisor = await _context.Advisors.FirstOrDefaultAsync(a => a.Email.ToLower() == lower);
        var namePart = lower.Split('@')[0];

        long savedAdvisorId = 0;
        long savedDeptId = departmentId > 0 ? departmentId.Value : 1;

        if (existingAdvisor == null)
        {
            var newAdvisor = new Advisor
            {
                Email = lower,
                FullName = !string.IsNullOrWhiteSpace(fullName) ? fullName.Trim() : namePart,
                Title = !string.IsNullOrWhiteSpace(title) ? title.Trim() : "Asesor Académico",
                DepartmentId = savedDeptId,
                AdvisorType = (advisorType.HasValue && advisorType.Value == 2) ? AdvisorType.External : AdvisorType.Internal,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            };
            _context.Advisors.Add(newAdvisor);
            await _context.SaveChangesAsync();
            savedAdvisorId = newAdvisor.Id;
        }
        else
        {
            existingAdvisor.IsActive = true;
            existingAdvisor.DeletedAt = null;
            existingAdvisor.DeletedBy = null;
            if (!string.IsNullOrWhiteSpace(fullName)) existingAdvisor.FullName = fullName.Trim();
            if (!string.IsNullOrWhiteSpace(title)) existingAdvisor.Title = title.Trim();
            if (departmentId > 0) existingAdvisor.DepartmentId = departmentId.Value;
            if (advisorType.HasValue && advisorType.Value > 0) existingAdvisor.AdvisorType = advisorType.Value == 2 ? AdvisorType.External : AdvisorType.Internal;
            existingAdvisor.UpdatedAt = DateTime.UtcNow;
            existingAdvisor.UpdatedBy = null;
            _context.Advisors.Update(existingAdvisor);
            await _context.SaveChangesAsync();
            savedAdvisorId = existingAdvisor.Id;
            savedDeptId = existingAdvisor.DepartmentId;
        }

        var deptLink = await _context.AdvisorDepartments.FirstOrDefaultAsync(ad => ad.AdvisorId == savedAdvisorId && ad.DepartmentId == savedDeptId);
        if (deptLink == null)
        {
            _context.AdvisorDepartments.Add(new AdvisorDepartment
            {
                AdvisorId = savedAdvisorId,
                DepartmentId = savedDeptId,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
            await _context.SaveChangesAsync();
        }
    }

    public async Task EnsureCareerHeadProfileAsync(string email, string? fullName, string? title, long careerId, long? createdByUserId, long? updatedByUserId)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existing = await _context.CareerHeads.FirstOrDefaultAsync(c => c.Email.ToLower() == lower);
        var namePart = lower.Split('@')[0];
        string resolvedFullName;
        string resolvedTitle;
        long resolvedCareerId = careerId > 0 ? careerId : 1;

        if (existing == null)
        {
            resolvedFullName = !string.IsNullOrWhiteSpace(fullName) ? fullName.Trim() : namePart;
            resolvedTitle = !string.IsNullOrWhiteSpace(title) ? title.Trim() : "Jefe de Carrera";

            _context.CareerHeads.Add(new CareerHead
            {
                Email = lower,
                FullName = resolvedFullName,
                Title = resolvedTitle,
                CareerId = resolvedCareerId,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
        }
        else
        {
            existing.IsActive = true;
            existing.DeletedAt = null;
            existing.DeletedBy = null;
            if (!string.IsNullOrWhiteSpace(fullName)) existing.FullName = fullName.Trim();
            if (!string.IsNullOrWhiteSpace(title)) existing.Title = title.Trim();
            if (careerId > 0) existing.CareerId = careerId;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = null;
            _context.CareerHeads.Update(existing);

            resolvedFullName = existing.FullName;
            resolvedTitle = existing.Title ?? "Jefe de Carrera";
            resolvedCareerId = existing.CareerId > 0 ? existing.CareerId : 1;
        }
        await _context.SaveChangesAsync();

        await EnsureAdvisorProfileAsync(
            lower,
            resolvedFullName,
            resolvedTitle,
            resolvedCareerId,
            (int)AdvisorType.Internal);
    }

    private async Task SetStudentProfileActiveForRoleAsync(string email, Guid? centralId, bool isStudent)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var students = await _context.Students
            .Where(s => centralId.HasValue
                ? s.LoginControlUserId == centralId.Value
                : s.LoginControlUserId == null && s.Email.ToLower() == lower)
            .ToListAsync();

        foreach (var student in students)
        {
            if (student.IsActive == isStudent) continue;
            student.IsActive = isStudent;
            student.IsVisible = isStudent;
            student.UpdatedAt = DateTime.UtcNow;
            student.UpdatedBy = _currentUser.Email;
            student.DeletedAt = isStudent ? null : DateTime.UtcNow;
            student.DeletedBy = isStudent ? null : _currentUser.Email;
        }
        if (students.Any()) await _context.SaveChangesAsync();
    }

    public async Task CleanupProfilesForEmailAsync(string email, UserRole role, Guid? centralId = null)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        if (role != UserRole.Advisor && role != UserRole.Academic && role != UserRole.CareerHead)
        {
            var advisors = await _context.Advisors.Where(a => a.Email.ToLower() == lower).ToListAsync();
            if (advisors.Any()) _context.Advisors.RemoveRange(advisors);
        }

        if (role != UserRole.Student)
            await SetStudentProfileActiveForRoleAsync(lower, centralId, false);

        if (role != UserRole.CareerHead)
        {
            var careerHeads = await _context.CareerHeads.Where(c => c.Email.ToLower() == lower).ToListAsync();
            if (careerHeads.Any()) _context.CareerHeads.RemoveRange(careerHeads);
        }

        if (role != UserRole.Coordinator)
        {
            var userCareers = await _context.UserCareers.Where(uc => uc.Email.ToLower() == lower).ToListAsync();
            if (userCareers.Any()) _context.UserCareers.RemoveRange(userCareers);
        }

        await _context.SaveChangesAsync();
    }

    private async Task<List<long>> GetUserCareerIdsAsync(string email)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        return await _context.UserCareers
            .AsNoTracking()
            .Where(uc => uc.Email.ToLower() == lower && uc.IsActive)
            .Select(uc => uc.CareerId)
            .ToListAsync();
    }

    private async Task SyncUserCareersAsync(string email, List<long> careerIds)
    {
        var lower = (email ?? "").Trim().ToLowerInvariant();
        var existing = await _context.UserCareers.Where(uc => uc.Email.ToLower() == lower).ToListAsync();
        if (existing.Any()) _context.UserCareers.RemoveRange(existing);

        var distinct = careerIds.Where(cid => cid > 0).Distinct().ToList();
        foreach (var cid in distinct)
        {
            _context.UserCareers.Add(new UserCareer
            {
                Email = lower,
                CareerId = cid,
                IsActive = true,
                IsVisible = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = null
            });
        }

        await _context.SaveChangesAsync();
    }

    private static UserRole? MapStringToUserRole(string str) => (str ?? "").ToLowerInvariant().Replace("_", "") switch
    {
        "student" or "estudiante" => UserRole.Student,
        "advisor" or "asesor" => UserRole.Advisor,
        "academico" or "academic" or "departmenthead" or "jefatura" => UserRole.Academic,
        "vinculacion" => UserRole.Vinculacion,
        "director" => UserRole.Director,
        "admin" or "administrador" or "superadmin" => UserRole.Admin,
        "jefecarrera" or "careerhead" => UserRole.CareerHead,
        "coordinadora" or "coordinador" or "coordinator" => UserRole.Coordinator,
        _ => null
    };
}
