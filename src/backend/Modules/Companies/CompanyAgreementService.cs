using TecNM.Residency.Common;

namespace TecNM.Residency.Companies;

public interface ICompanyAgreementService
{
    Task<Result<CompanyAgreementDto>> GetAgreementByIdAsync(long agreementId);
    Task<Result<List<CompanyAgreementDto>>> GetAgreementsByCompanyIdAsync(long companyId);
    Task<Result<PaginatedResult<CompanyAgreementDto>>> GetAgreementsPagedAsync(PaginationQuery query, string? statusFilter);
    Task<Result<CompanyAgreementDto>> CreateAgreementAsync(SaveCompanyAgreementDto dto, long? userId = null);
    Task<Result<CompanyAgreementDto>> UpdateAgreementAsync(long agreementId, SaveCompanyAgreementDto dto, long? userId = null);
    Task<Result<bool>> DeleteAgreementAsync(long agreementId);
}

public class CompanyAgreementService : ICompanyAgreementService
{
    private readonly ICompanyRepository _repository;

    public CompanyAgreementService(ICompanyRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<CompanyAgreementDto>> GetAgreementByIdAsync(long agreementId)
    {
        var agreement = await _repository.GetAgreementByIdAsync(agreementId);
        if (agreement == null)
            return Result<CompanyAgreementDto>.Failure("Convenio no encontrado.", 404);

        return Result<CompanyAgreementDto>.Success(MapToAgreementDto(agreement));
    }

    public async Task<Result<List<CompanyAgreementDto>>> GetAgreementsByCompanyIdAsync(long companyId)
    {
        var agreements = await _repository.GetAgreementsByCompanyIdAsync(companyId);
        return Result<List<CompanyAgreementDto>>.Success(agreements.Select(MapToAgreementDto).ToList());
    }

    public async Task<Result<PaginatedResult<CompanyAgreementDto>>> GetAgreementsPagedAsync(PaginationQuery query, string? statusFilter)
    {
        var paged = await _repository.GetAgreementsPagedAsync(query, statusFilter);
        var dtos = paged.Items.Select(MapToAgreementDto).ToList();
        return Result<PaginatedResult<CompanyAgreementDto>>.Success(
            PaginatedResult<CompanyAgreementDto>.Create(dtos, paged.TotalCount, paged.PageNumber, paged.PageSize));
    }

    public async Task<Result<CompanyAgreementDto>> CreateAgreementAsync(SaveCompanyAgreementDto dto, long? userId = null)
    {
        var agreement = new CompanyAgreement
        {
            ArchiveId = dto.ArchiveId?.Trim(),
            ExpirationDate = dto.ExpirationDate,
            ProcessStatus = null,
            PitCode = dto.PitCode?.Trim(),
            CiaType = dto.CiaType?.Trim(),
            IsActive = true,
            IsVisible = true,
            CreatedBy = null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var created = await _repository.AddAgreementAsync(agreement, dto.Companies ?? new List<SaveAgreementCompanyItemDto>());
        var reloaded = await _repository.GetAgreementByIdAsync(created.Id);
        return Result<CompanyAgreementDto>.Success(MapToAgreementDto(reloaded ?? created));
    }

    public async Task<Result<CompanyAgreementDto>> UpdateAgreementAsync(long agreementId, SaveCompanyAgreementDto dto, long? userId = null)
    {
        var agreement = await _repository.GetAgreementByIdAsync(agreementId);
        if (agreement == null)
            return Result<CompanyAgreementDto>.Failure("Convenio no encontrado.", 404);

        agreement.ArchiveId = dto.ArchiveId?.Trim();
        agreement.ExpirationDate = dto.ExpirationDate;
        agreement.ProcessStatus = !string.IsNullOrWhiteSpace(dto.ProcessStatus) ? dto.ProcessStatus.Trim().ToUpperInvariant() : null;
        agreement.PitCode = dto.PitCode?.Trim();
        agreement.CiaType = dto.CiaType?.Trim();
        agreement.UpdatedBy = null;
        agreement.UpdatedAt = DateTime.UtcNow;

        await _repository.UpdateAgreementAsync(agreement, dto.Companies ?? new List<SaveAgreementCompanyItemDto>());
        var reloaded = await _repository.GetAgreementByIdAsync(agreementId);
        return Result<CompanyAgreementDto>.Success(MapToAgreementDto(reloaded ?? agreement));
    }

    public async Task<Result<bool>> DeleteAgreementAsync(long agreementId)
    {
        var agreement = await _repository.GetAgreementByIdAsync(agreementId);
        if (agreement == null)
            return Result<bool>.Failure("Convenio no encontrado.", 404);

        await _repository.DeleteAgreementAsync(agreementId);
        return Result<bool>.Success(true);
    }

    private static CompanyAgreementDto MapToAgreementDto(CompanyAgreement a) => new(
        a.Id,
        a.ArchiveId,
        a.CalculateStatus(),
        a.ExpirationDate,
        a.ExpirationDate?.ToString("dd/MM/yyyy"),
        a.ProcessStatus,
        a.PitCode,
        a.CiaType,
        a.AgreementCompanies != null
            ? a.AgreementCompanies
                .Where(ac => ac.Company != null)
                .Select(ac => new AgreementCompanyItemDto(
                    ac.Company!.Id,
                    ac.Company.Name,
                    ac.Company.LegalName,
                    ac.Company.TradeName,
                    ac.Company.Rfc,
                    ac.Company.Sector,
                    ac.AgreementScope))
                .ToList()
            : new List<AgreementCompanyItemDto>(),
        a.IsActive,
        a.CreatedAt,
        a.UpdatedAt
    );
}
