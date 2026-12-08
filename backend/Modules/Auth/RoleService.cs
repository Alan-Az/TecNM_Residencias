using TecNM.Residency.Common;
using TecNM.Residency.Common.EmailVerification;

namespace TecNM.Residency.Auth;

public class RoleService : IRoleService
{
    private readonly IRoleRepository _roleRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailVerificationService _emailVerificationService;

    public RoleService(
        IRoleRepository roleRepository,
        ICurrentUserService currentUser,
        IEmailVerificationService emailVerificationService)
    {
        _roleRepository = roleRepository;
        _currentUser = currentUser;
        _emailVerificationService = emailVerificationService;
    }

    public async Task<Result<PaginatedResult<RoleResponseDto>>> GetPagedRolesAsync(PaginationQuery query, bool includeInactive = false)
    {
        var paged = await _roleRepository.GetPagedRolesAsync(query, includeInactive);
        var dtos = paged.Items.Select(MapRoleToDto);
        var result = PaginatedResult<RoleResponseDto>.Create(
            dtos, paged.TotalCount, paged.PageNumber, paged.PageSize);
        return Result<PaginatedResult<RoleResponseDto>>.Success(result);
    }

    public async Task<Result<RoleResponseDto>> GetRoleByIdAsync(long id)
    {
        var role = await _roleRepository.GetRoleByIdAsync(id);
        if (role == null)
            return Result<RoleResponseDto>.Failure("Rol no encontrado", 404);

        return Result<RoleResponseDto>.Success(MapRoleToDto(role));
    }

    public async Task<Result<RoleResponseDto>> CreateRoleAsync(CreateRoleDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            return Result<RoleResponseDto>.Failure("El código y el nombre del rol son obligatorios", 400);

        var code = CareerHeadRole.IsCode(dto.Code) ? "jefecarrera" : dto.Code.Trim().ToLowerInvariant();
        var existing = await _roleRepository.GetRoleByCodeAsync(code);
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

        var created = await _roleRepository.CreateRoleAsync(role, dto.PermissionIds ?? new List<long>());
        return Result<RoleResponseDto>.Success(MapRoleToDto(created));
    }

    public async Task<Result<RoleResponseDto>> UpdateRoleAsync(long id, UpdateRoleDto dto)
    {
        var role = await _roleRepository.GetRoleByIdAsync(id);
        if (role == null)
            return Result<RoleResponseDto>.Failure("Rol no encontrado", 404);

        if (string.IsNullOrWhiteSpace(dto.Name))
            return Result<RoleResponseDto>.Failure("El nombre del rol es obligatorio", 400);

        role.Name = dto.Name.Trim();
        role.Description = dto.Description?.Trim();
        role.UpdatedAt = DateTime.UtcNow;
        role.UpdatedBy = _currentUser.Email;

        var updated = await _roleRepository.UpdateRoleAsync(role, dto.PermissionIds ?? new List<long>());
        return Result<RoleResponseDto>.Success(MapRoleToDto(updated));
    }

    public async Task<Result<bool>> SoftDeleteRoleAsync(long id)
    {
        var role = await _roleRepository.GetRoleByIdAsync(id);
        if (role == null)
            return Result<bool>.Failure("Rol no encontrado", 404);

        var success = await _roleRepository.SoftDeleteRoleAsync(id, _currentUser.UserId);
        return Result<bool>.Success(success);
    }

    public async Task<Result<List<ModulePermissionsDto>>> GetModulesWithPermissionsAsync()
    {
        var modules = await _roleRepository.GetModulesWithPermissionsAsync();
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
        var usersList = await _roleRepository.GetUsersForManagementListAsync(roleFilter, search, includeInactive);
        var dtos = new List<UserRoleManagementDto>();

        foreach (var u in usersList)
        {
            var dto = MapUserToDto(u);

            var student = await _roleRepository.GetStudentByEmailAsync(u.Email);
            if (student != null)
            {
                dto.ControlNumber = student.ControlNumber ?? dto.ControlNumber;
                dto.FirstName = student.FirstName ?? dto.FirstName;
                dto.LastName = student.LastName ?? dto.LastName;
                dto.LastName2 = student.LastName2 ?? dto.LastName2;
                dto.CareerId = student.CareerId > 0 ? student.CareerId : dto.CareerId;
                dto.AcademicPeriodId = student.AcademicPeriodId;
            }

            var advisor = await _roleRepository.GetAdvisorByEmailAsync(u.Email);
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

            var careerHead = await _roleRepository.GetCareerHeadByEmailAsync(u.Email);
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

            var userCareers = await _roleRepository.GetUserCareerIdsAsync(u.Email);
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
        var users = await _roleRepository.GetUserOptionsAsync();
        return Result<List<UserOptionDto>>.Success(users);
    }

    public async Task<Result<byte[]>> ExportRolesPdfAsync(string? search, string? sortBy, string? sortDir, bool includeInactive = false)
    {
        var roles = await _roleRepository.GetAllRolesForExportAsync(search, sortBy, sortDir, includeInactive);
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
        var users = await _roleRepository.GetAllUsersForExportAsync(search, roleFilter, sortBy, sortDir, includeInactive);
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
            await using var transaction = await _roleRepository.BeginUserWriteAsync();
            var success = await _roleRepository.AssignUserRolesAsync(userId, distinctRoles, _currentUser.UserId);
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
            await using var transaction = await _roleRepository.BeginUserWriteAsync();
            var success = await _roleRepository.ToggleUserAdminStatusAsync(userId, dto.IsAdmin, _currentUser.UserId);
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

        var emailUsed = await _roleRepository.IsEmailInUseAsync(cleanEmail);
        if (emailUsed)
            return Result<UserRoleManagementDto>.Failure("El correo electrónico ya se encuentra registrado.", 400);

        var selectedRole = await _roleRepository.GetRoleByIdAsync(dto.RoleId);
        if (selectedRole == null)
            return Result<UserRoleManagementDto>.Failure("El rol seleccionado no existe", 404);

        var isSuperAdmin = selectedRole.Code.Equals("superadmin", StringComparison.OrdinalIgnoreCase) || selectedRole.Code.Equals("admin", StringComparison.OrdinalIgnoreCase);
        var baseUserRole = MapCodeToUserRole(selectedRole.Code);

        if (baseUserRole == UserRole.Student && !string.IsNullOrWhiteSpace(dto.ControlNumber))
        {
            var controlNumUsed = await _roleRepository.IsControlNumberInUseAsync(dto.ControlNumber);
            if (controlNumUsed)
                return Result<UserRoleManagementDto>.Failure("El número de control ya se encuentra registrado.", 400);
        }

        try
        {
            await using var transaction = await _roleRepository.BeginUserWriteAsync();
            var created = await _roleRepository.CreateUserAsync(cleanEmail, isSuperAdmin, new List<long> { dto.RoleId }, _currentUser.UserId);

            var advisorFullName = dto.FullName;
            if (string.IsNullOrWhiteSpace(advisorFullName) && (!string.IsNullOrWhiteSpace(dto.FirstName) || !string.IsNullOrWhiteSpace(dto.LastName)))
            {
                advisorFullName = $"{dto.FirstName} {dto.LastName}".Trim();
            }

            if (baseUserRole == UserRole.Student)
            {
                await _roleRepository.EnsureStudentProfileAsync(created.Email, dto.ControlNumber, dto.FirstName, dto.LastName, dto.LastName2, dto.CareerId, dto.AcademicPeriodId, _currentUser.UserId, _currentUser.UserId);
            }

            if (baseUserRole == UserRole.Advisor || baseUserRole == UserRole.Academic)
            {
                await _roleRepository.EnsureAdvisorProfileAsync(created.Email, advisorFullName, dto.Title, dto.DepartmentId, dto.AdvisorType, _currentUser.UserId, _currentUser.UserId);
            }

            if (baseUserRole == UserRole.CareerHead)
            {
                await _roleRepository.EnsureCareerHeadProfileAsync(created.Email, advisorFullName, dto.Title, dto.CareerId ?? 1, _currentUser.UserId, _currentUser.UserId);
            }

            await _roleRepository.CleanupProfilesForEmailAsync(created.Email, baseUserRole);

            var responseDto = MapUserToDto(created);
            var createdStudent = await _roleRepository.GetStudentByEmailAsync(created.Email);
            if (createdStudent != null)
            {
                responseDto.ControlNumber = createdStudent.ControlNumber;
                responseDto.FirstName = createdStudent.FirstName;
                responseDto.LastName = createdStudent.LastName;
                responseDto.LastName2 = createdStudent.LastName2;
                responseDto.CareerId = createdStudent.CareerId;
                responseDto.AcademicPeriodId = createdStudent.AcademicPeriodId;
            }
            var createdAdvisor = await _roleRepository.GetAdvisorByEmailAsync(created.Email);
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
            var createdCareerHead = await _roleRepository.GetCareerHeadByEmailAsync(created.Email);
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
                    await _roleRepository.SyncUserCareersAsync(created.Email, cids, _currentUser.UserId);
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
        var user = await _roleRepository.GetUserByIdAsync(userId);
        if (user == null)
            return Result<UserRoleManagementDto>.Failure("Usuario no encontrado", 404);

        var originalEmail = user.Email;
        if (!string.IsNullOrWhiteSpace(dto.Email) && !dto.Email.Trim().Equals(user.Email, StringComparison.OrdinalIgnoreCase))
        {
            var emailVerification = await _emailVerificationService.ValidateAndVerifyEmailAsync(dto.Email);
            if (!emailVerification.IsSuccess)
                return Result<UserRoleManagementDto>.Failure(emailVerification.ErrorMessage!, emailVerification.StatusCode ?? 400);

            var cleanEmail = emailVerification.Data!;
            var emailUsed = await _roleRepository.IsEmailInUseAsync(cleanEmail, originalEmail);
            if (emailUsed)
                return Result<UserRoleManagementDto>.Failure("El correo electrónico ya se encuentra registrado por otro usuario.", 400);
            user.Email = cleanEmail;
        }

        if (user.Role == UserRole.Student && !string.IsNullOrWhiteSpace(dto.ControlNumber))
        {
            var cleanControlNum = StringSanitizer.SanitizeControlNumber(dto.ControlNumber);
            dto.ControlNumber = cleanControlNum;
            var controlNumUsed = await _roleRepository.IsControlNumberInUseAsync(cleanControlNum, originalEmail);
            if (controlNumUsed)
                return Result<UserRoleManagementDto>.Failure("El número de control ya se encuentra registrado por otro estudiante.", 400);
        }

        dto.FirstName = StringSanitizer.SanitizeText(dto.FirstName);
        dto.LastName = StringSanitizer.SanitizeText(dto.LastName);
        dto.LastName2 = StringSanitizer.SanitizeText(dto.LastName2);

        if (dto.RoleId > 0)
        {
            var selectedRole = await _roleRepository.GetRoleByIdAsync(dto.RoleId);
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
            await using var transaction = await _roleRepository.BeginUserWriteAsync();
            var roleIdsList = dto.RoleId > 0 ? new List<long> { dto.RoleId } : user.UserRoles.Select(ur => ur.RoleId).ToList();
            var updated = await _roleRepository.UpdateUserAsync(userId, user.Email, user.IsAdmin, roleIdsList, _currentUser.UserId);

            var advisorFullName = dto.FullName;
            if (string.IsNullOrWhiteSpace(advisorFullName) && (!string.IsNullOrWhiteSpace(dto.FirstName) || !string.IsNullOrWhiteSpace(dto.LastName)))
            {
                advisorFullName = $"{dto.FirstName} {dto.LastName}".Trim();
            }

            if (updated.Role == UserRole.Student)
            {
                await _roleRepository.EnsureStudentProfileAsync(updated.Email, dto.ControlNumber, dto.FirstName, dto.LastName, dto.LastName2, dto.CareerId, dto.AcademicPeriodId, _currentUser.UserId, _currentUser.UserId);
            }

            if (updated.Role == UserRole.Advisor || updated.Role == UserRole.Academic)
            {
                await _roleRepository.EnsureAdvisorProfileAsync(updated.Email, advisorFullName, dto.Title, dto.DepartmentId, dto.AdvisorType, _currentUser.UserId, _currentUser.UserId);
            }

            if (updated.Role == UserRole.CareerHead)
            {
                await _roleRepository.EnsureCareerHeadProfileAsync(updated.Email, advisorFullName, dto.Title, dto.CareerId ?? 0, _currentUser.UserId, _currentUser.UserId);
            }

            if (updated.Role == UserRole.Coordinator || dto.CareerIds != null)
            {
                var careersToSync = dto.CareerIds ?? (dto.CareerId.HasValue && dto.CareerId.Value > 0 ? new List<long> { dto.CareerId.Value } : new List<long>());
                await _roleRepository.SyncUserCareersAsync(updated.Email, careersToSync, _currentUser.UserId);
            }

            await _roleRepository.CleanupProfilesForEmailAsync(updated.Email, updated.Role);

            var responseDto = MapUserToDto(updated);
            if (updated.Role == UserRole.Coordinator)
            {
                responseDto.CareerIds = await _roleRepository.GetUserCareerIdsAsync(updated.Email);
            }
            var updatedStudent = await _roleRepository.GetStudentByEmailAsync(updated.Email);
            if (updatedStudent != null)
            {
                responseDto.ControlNumber = updatedStudent.ControlNumber;
                responseDto.FirstName = updatedStudent.FirstName;
                responseDto.LastName = updatedStudent.LastName;
                responseDto.LastName2 = updatedStudent.LastName2;
                responseDto.CareerId = updatedStudent.CareerId;
                responseDto.AcademicPeriodId = updatedStudent.AcademicPeriodId;
            }
            var updatedAdvisor = await _roleRepository.GetAdvisorByEmailAsync(updated.Email);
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
            var updatedCareerHead = await _roleRepository.GetCareerHeadByEmailAsync(updated.Email);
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
}
