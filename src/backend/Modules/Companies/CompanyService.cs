using TecNM.Residency.Common;

namespace TecNM.Residency.Companies;

public class CompanyService : ICompanyService
{
    private readonly ICompanyRepository _repository;
    private readonly ICompanyImportService _importService;
    private readonly ICompanyAgreementService _agreementService;

    public CompanyService(
        ICompanyRepository repository,
        ICompanyImportService? importService = null,
        ICompanyAgreementService? agreementService = null)
    {
        _repository = repository;
        _importService = importService ?? new CompanyImportService(repository);
        _agreementService = agreementService ?? new CompanyAgreementService(repository);
    }

    public async Task<Result<PaginatedResult<CompanyResponseDto>>> GetPagedAsync(PaginationQuery query, string? status, bool includeInactive = false, bool onlyWithActiveAgreement = false)
    {
        var paged = await _repository.GetPagedAsync(query, status, includeInactive, onlyWithActiveAgreement);
        var dtos = paged.Items.Select(MapToResponseDto).ToList();

        var result = PaginatedResult<CompanyResponseDto>.Create(
            dtos,
            paged.TotalCount,
            paged.PageNumber,
            paged.PageSize
        );

        return Result<PaginatedResult<CompanyResponseDto>>.Success(result);
    }

    public async Task<Result<IEnumerable<CompanyResponseDto>>> GetAllAsync(bool includeInactive = false, bool onlyWithActiveAgreement = false)
    {
        var companies = await _repository.GetAllAsync(includeInactive, onlyWithActiveAgreement);
        var dtos = companies.Select(MapToResponseDto);
        return Result<IEnumerable<CompanyResponseDto>>.Success(dtos);
    }

    public async Task<Result<byte[]>> ExportPdfAsync(string? search = null, string? sector = null, string? sortBy = null, string? sortDir = null, bool includeInactive = false)
    {
        var companies = await _repository.GetAllForExportAsync(search, sector, sortBy, sortDir, includeInactive);
        var definition = new PdfTableDefinition
        {
            Title = "Directorio Institucional de Empresas Receptoras - TecNM Campus Monclova",
            Headers = new List<string> { "Nombre / Razón Social", "RFC", "Sector", "Contacto", "Correo", "Teléfono", "Convenio", "Estado" },
            Rows = companies.Select(c =>
            {
                var hasActiveAgreement = c.HasAgreement || (c.AgreementCompanies != null && c.AgreementCompanies.Any(ac => ac.Agreement != null && ac.Agreement.IsActiveAgreement));
                return new List<string>
                {
                    !string.IsNullOrWhiteSpace(c.Name) ? c.Name : (c.LegalName ?? string.Empty),
                    c.Rfc ?? string.Empty,
                    c.Sector ?? string.Empty,
                    c.ContactName ?? string.Empty,
                    c.ContactEmail ?? string.Empty,
                    c.ContactPhone ?? string.Empty,
                    hasActiveAgreement ? "Vigente" : "Sin convenio",
                    c.IsActive ? "Activo" : "Inactivo"
                };
            }).ToList()
        };

        return Result<byte[]>.Success(PdfExportService.GenerateTablePdf(definition));
    }

    public async Task<Result<CompanyResponseDto>> GetByIdAsync(long id)
    {
        var company = await _repository.GetByIdAsync(id);
        if (company == null)
        {
            return Result<CompanyResponseDto>.Failure("Empresa no encontrada");
        }

        return Result<CompanyResponseDto>.Success(MapToResponseDto(company));
    }

    public async Task<Result<CompanyResponseDto>> CreateAsync(CreateCompanyDto dto, long? createdByUserId = null)
    {
        var primaryName = !string.IsNullOrWhiteSpace(dto.Name) 
            ? dto.Name.Trim() 
            : (!string.IsNullOrWhiteSpace(dto.LegalName) ? dto.LegalName.Trim() : dto.TradeName?.Trim());

        if (string.IsNullOrWhiteSpace(primaryName))
        {
            return Result<CompanyResponseDto>.Failure("El nombre o razón social de la empresa es obligatorio");
        }

        string? cleanRfc = !string.IsNullOrWhiteSpace(dto.Rfc) ? dto.Rfc.Trim().ToUpperInvariant() : null;
        var normalizedSize = NormalizeCompanySize(dto.CompanySize);
        if (string.IsNullOrWhiteSpace(normalizedSize))
        {
            return Result<CompanyResponseDto>.Failure("El tamaño de la empresa es obligatorio (1 - Chica, 2 - Mediana, 3 - Grande)");
        }
        if (cleanRfc != null)
        {
            var existingRfc = await _repository.GetByRfcAsync(cleanRfc);
            if (existingRfc != null)
            {
                return Result<CompanyResponseDto>.Failure("Ya existe una empresa registrada con ese RFC");
            }
        }

        var street = dto.Street?.Trim();
        var number = dto.Number?.Trim();
        var colonia = dto.Colonia?.Trim();
        var city = dto.City?.Trim();
        var state = dto.State?.Trim();
        var postalCode = dto.PostalCode?.Trim();

        string? compositeAddress = dto.Address?.Trim();
        if (string.IsNullOrWhiteSpace(compositeAddress) && (!string.IsNullOrWhiteSpace(street) || !string.IsNullOrWhiteSpace(city)))
        {
            compositeAddress = $"{street} #{number}, Col. {colonia}, {city}, {state}, C.P. {postalCode}".Trim();
        }

        var company = new Company
        {
            Name = primaryName,
            LegalName = !string.IsNullOrWhiteSpace(dto.LegalName) ? dto.LegalName.Trim() : null,
            TradeName = !string.IsNullOrWhiteSpace(dto.TradeName) ? dto.TradeName.Trim() : null,
            Rfc = cleanRfc,
            Sector = dto.Sector?.Trim(),
            CompanySize = NormalizeCompanySize(dto.CompanySize),
            Address = compositeAddress,
            Street = street,
            Number = number,
            Colonia = colonia,
            City = city,
            State = state,
            PostalCode = postalCode,
            ContactName = dto.ContactName.Trim(),
            ContactEmail = dto.ContactEmail.Trim(),
            ContactPhone = dto.ContactPhone?.Trim(),
            HasAgreement = false,
            IsActive = true,
            IsVisible = true,
            CreatedBy = null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var created = await _repository.AddAsync(company);
        return Result<CompanyResponseDto>.Success(MapToResponseDto(created));
    }

    public async Task<Result<CompanyResponseDto>> UpdateAsync(long id, UpdateCompanyDto dto, long? updatedByUserId = null)
    {
        var company = await _repository.GetByIdAsync(id);
        if (company == null)
        {
            return Result<CompanyResponseDto>.Failure("Empresa no encontrada");
        }

        var primaryName = !string.IsNullOrWhiteSpace(dto.Name) 
            ? dto.Name.Trim() 
            : (!string.IsNullOrWhiteSpace(dto.LegalName) ? dto.LegalName.Trim() : dto.TradeName?.Trim());

        if (string.IsNullOrWhiteSpace(primaryName))
        {
            return Result<CompanyResponseDto>.Failure("El nombre o razón social de la empresa es obligatorio");
        }

        string? cleanRfc = !string.IsNullOrWhiteSpace(dto.Rfc) ? dto.Rfc.Trim().ToUpperInvariant() : null;
        if (cleanRfc != null)
        {
            var existingRfc = await _repository.GetByRfcAsync(cleanRfc);
            if (existingRfc != null && existingRfc.Id != id)
            {
                return Result<CompanyResponseDto>.Failure("Ya existe otra empresa con ese RFC");
            }
        }

        var street = dto.Street?.Trim();
        var number = dto.Number?.Trim();
        var colonia = dto.Colonia?.Trim();
        var city = dto.City?.Trim();
        var state = dto.State?.Trim();
        var postalCode = dto.PostalCode?.Trim();

        string? compositeAddress = dto.Address?.Trim();
        if (!string.IsNullOrWhiteSpace(street) || !string.IsNullOrWhiteSpace(city))
        {
            compositeAddress = $"{street} #{number}, Col. {colonia}, {city}, {state}, C.P. {postalCode}".Trim();
        }

        company.Name = primaryName;
        company.LegalName = !string.IsNullOrWhiteSpace(dto.LegalName) ? dto.LegalName.Trim() : null;
        company.TradeName = !string.IsNullOrWhiteSpace(dto.TradeName) ? dto.TradeName.Trim() : null;
        company.Rfc = cleanRfc;
        company.Sector = dto.Sector?.Trim();
        var normalizedSize = NormalizeCompanySize(dto.CompanySize);
        if (string.IsNullOrWhiteSpace(normalizedSize) && string.IsNullOrWhiteSpace(company.CompanySize))
        {
            return Result<CompanyResponseDto>.Failure("El tamaño de la empresa es obligatorio (1 - Chica, 2 - Mediana, 3 - Grande)");
        }
        if (!string.IsNullOrWhiteSpace(normalizedSize))
        {
            company.CompanySize = normalizedSize;
        }
        company.Address = compositeAddress ?? company.Address;
        company.Street = street ?? company.Street;
        company.Number = number ?? company.Number;
        company.Colonia = colonia ?? company.Colonia;
        company.City = city ?? company.City;
        company.State = state ?? company.State;
        company.PostalCode = postalCode ?? company.PostalCode;
        company.ContactName = dto.ContactName.Trim();
        company.ContactEmail = dto.ContactEmail.Trim();
        company.ContactPhone = dto.ContactPhone?.Trim();
        company.UpdatedBy = null;
        company.UpdatedAt = DateTime.UtcNow;

        await _repository.UpdateAsync(company);
        return Result<CompanyResponseDto>.Success(MapToResponseDto(company));
    }

    public async Task<Result<bool>> SoftDeleteAsync(long id, long deletedByUserId)
    {
        var company = await _repository.GetByIdAsync(id);
        if (company == null)
        {
            return Result<bool>.Failure("Empresa no encontrada");
        }

        company.IsActive = false;
        company.DeletedBy = null;
        company.DeletedAt = DateTime.UtcNow;

        await _repository.UpdateAsync(company);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ReactivateAsync(long id)
    {
        var company = await _repository.GetByIdAsync(id);
        if (company == null)
        {
            return Result<bool>.Failure("Empresa no encontrada");
        }

        company.IsActive = true;
        company.DeletedBy = null;
        company.DeletedAt = null;
        company.UpdatedAt = DateTime.UtcNow;

        await _repository.UpdateAsync(company);
        return Result<bool>.Success(true);
    }

    public Task<Result<BatchImportResultDto>> ImportExcelAsync(Microsoft.AspNetCore.Http.IFormFile file, long? createdByUserId = null) =>
        _importService.ImportExcelAsync(file, createdByUserId);

    public Task<Result<CompanyAgreementDto>> GetAgreementByIdAsync(long agreementId) =>
        _agreementService.GetAgreementByIdAsync(agreementId);

    public Task<Result<List<CompanyAgreementDto>>> GetAgreementsByCompanyIdAsync(long companyId) =>
        _agreementService.GetAgreementsByCompanyIdAsync(companyId);

    public Task<Result<PaginatedResult<CompanyAgreementDto>>> GetAgreementsPagedAsync(PaginationQuery query, string? statusFilter) =>
        _agreementService.GetAgreementsPagedAsync(query, statusFilter);

    public Task<Result<CompanyAgreementDto>> CreateAgreementAsync(SaveCompanyAgreementDto dto, long? userId = null) =>
        _agreementService.CreateAgreementAsync(dto, userId);

    public Task<Result<CompanyAgreementDto>> UpdateAgreementAsync(long agreementId, SaveCompanyAgreementDto dto, long? userId = null) =>
        _agreementService.UpdateAgreementAsync(agreementId, dto, userId);

    public Task<Result<bool>> DeleteAgreementAsync(long agreementId) =>
        _agreementService.DeleteAgreementAsync(agreementId);

    public static string? NormalizeCompanySize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim().ToUpperInvariant();
        if (s == "1" || s.Contains("CHICA") || s.Contains("PEQUENA") || s.Contains("PEQUEÑA")) return "Chica";
        if (s == "2" || s.Contains("MEDIAN")) return "Mediana";
        if (s == "3" || s.Contains("GRAND")) return "Grande";
        return StringSanitizer.SanitizeText(raw);
    }

    private static CompanyResponseDto MapToResponseDto(Company company) => new(
        company.Id,
        company.Name,
        company.LegalName,
        company.TradeName,
        company.Rfc,
        company.Sector,
        company.CompanySize,
        company.Address,
        company.Street,
        company.Number,
        company.Colonia,
        company.City,
        company.State,
        company.PostalCode,
        company.ContactName,
        company.ContactEmail,
        company.ContactPhone,
        company.HasAgreement || (company.AgreementCompanies != null && company.AgreementCompanies.Any(ac => ac.Agreement != null && ac.Agreement.IsActiveAgreement)),
        company.IsActive,
        company.IsVisible,
        company.DisplayOrder,
        company.CreatedBy,
        company.UpdatedBy,
        company.DeletedBy,
        company.DeletedAt,
        company.CreatedAt,
        company.UpdatedAt
    );
}
