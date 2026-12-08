using TecNM.Residency.Common;

namespace TecNM.Residency.Companies;

public interface ICompanyImportService
{
    Task<Result<BatchImportResultDto>> ImportExcelAsync(Microsoft.AspNetCore.Http.IFormFile file, long? createdByUserId = null);
}

public class CompanyImportService : ICompanyImportService
{
    private readonly ICompanyRepository _repository;

    public CompanyImportService(ICompanyRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<BatchImportResultDto>> ImportExcelAsync(Microsoft.AspNetCore.Http.IFormFile file, long? createdByUserId = null)
    {
        if (file == null || file.Length == 0)
            return Result<BatchImportResultDto>.Failure("Debe seleccionar un archivo Excel válido.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".xlsx" && ext != ".xls")
            return Result<BatchImportResultDto>.Failure("El archivo debe ser un documento Excel con extensión .xlsx o .xls.");

        var expectedColumns = new List<string>
        {
            "Nombre", "RazonSocial", "NombreComercial", "RFC", "Sector", "Calle", "Numero", "Colonia", "Ciudad", "Estado", "CodigoPostal", "NombreContacto", "CorreoContacto", "TeléfonoContacto",
            "NumeroConvenio", "FechaCaducidad", "EstadoProceso", "AlcanceConvenio", "ClavePIT", "TipoCIA"
        };
        var optionalColumns = new List<string>
        {
            "Tamaño", "Tamano", "TamanoEmpresa", "TamañoEmpresa", "CompanySize"
        };

        using var stream = file.OpenReadStream();
        var (isValid, errorMessage, rows) = ExcelHelper.ParseExcelFile(stream, expectedColumns, optionalColumns);

        if (!isValid)
        {
            stream.Position = 0;
            var baseColumns = new List<string>
            {
                "Nombre", "RazonSocial", "NombreComercial", "RFC", "Sector", "Calle", "Numero", "Colonia", "Ciudad", "Estado", "CodigoPostal", "NombreContacto", "CorreoContacto", "TeléfonoContacto"
            };
            var baseParse = ExcelHelper.ParseExcelFile(stream, baseColumns, optionalColumns);
            if (baseParse.IsValid)
            {
                isValid = true;
                rows = baseParse.Rows;
            }
        }

        if (!isValid)
            return Result<BatchImportResultDto>.Failure(errorMessage ?? "Error de validación de encabezados en el archivo Excel.", 400);

        var validationError = ValidateRows(rows);
        if (validationError != null)
            return Result<BatchImportResultDto>.Failure(validationError, 400);

        var result = new BatchImportResultDto { TotalRows = rows.Count };
        int rowNum = 1;
        foreach (var row in rows)
        {
            rowNum++;
            var existing = await UpsertCompanyRowAsync(row, rowNum, result);
            await UpsertAgreementForRowAsync(row, existing);
        }

        return Result<BatchImportResultDto>.Success(result);
    }

    private static string? ValidateRows(List<Dictionary<string, string>> rows)
    {
        int checkRowNum = 1;
        foreach (var row in rows)
        {
            checkRowNum++;
            var name = row.GetValueOrDefault("Nombre")?.Trim();
            var tradeName = row.GetValueOrDefault("NombreComercial")?.Trim();
            var rfc = row.GetValueOrDefault("RFC")?.Trim();
            var sector = row.GetValueOrDefault("Sector")?.Trim();
            var calle = row.GetValueOrDefault("Calle")?.Trim();
            var numero = row.GetValueOrDefault("Numero")?.Trim();
            var colonia = row.GetValueOrDefault("Colonia")?.Trim();
            var ciudad = row.GetValueOrDefault("Ciudad")?.Trim();
            var estado = row.GetValueOrDefault("Estado")?.Trim();
            var codigoPostal = row.GetValueOrDefault("CodigoPostal")?.Trim();
            var contactName = row.GetValueOrDefault("NombreContacto")?.Trim();
            var contactEmail = row.GetValueOrDefault("CorreoContacto")?.Trim();
            var contactPhone = (row.GetValueOrDefault("TeléfonoContacto") ?? row.GetValueOrDefault("TelefonoContacto"))?.Trim();

            var archiveId = (row.GetValueOrDefault("NumeroConvenio") ?? row.GetValueOrDefault("Convenio") ?? row.GetValueOrDefault("Archivo"))?.Trim();
            var expRaw = (row.GetValueOrDefault("FechaCaducidad") ?? row.GetValueOrDefault("Vigencia") ?? row.GetValueOrDefault("FechaExpiracion"))?.Trim();
            var pit = (row.GetValueOrDefault("ClavePIT") ?? row.GetValueOrDefault("PIT"))?.Trim();
            var cia = (row.GetValueOrDefault("TipoCIA") ?? row.GetValueOrDefault("CIA"))?.Trim();
            var scope = (row.GetValueOrDefault("AlcanceConvenio") ?? row.GetValueOrDefault("Alcance") ?? row.GetValueOrDefault("Tipo1"))?.Trim();

            if (string.IsNullOrWhiteSpace(name)) return $"Fila {checkRowNum}: El Nombre de la empresa es obligatorio.";
            if (string.IsNullOrWhiteSpace(tradeName)) return $"Fila {checkRowNum}: El Nombre Comercial (Siglas) es obligatorio.";
            if (string.IsNullOrWhiteSpace(rfc)) return $"Fila {checkRowNum}: El RFC es obligatorio.";
            if (rfc.Length < 12 || rfc.Length > 13) return $"Fila {checkRowNum}: El RFC '{rfc}' no es válido (debe tener 12 o 13 caracteres).";
            if (string.IsNullOrWhiteSpace(sector)) return $"Fila {checkRowNum}: El Sector es obligatorio (ej. PUBLICO, SOCIAL, PRIVADO, EDUCATIVO).";

            var sizeRaw = (row.GetValueOrDefault("Tamaño") ?? row.GetValueOrDefault("Tamano") ?? row.GetValueOrDefault("TamanoEmpresa") ?? row.GetValueOrDefault("TamañoEmpresa") ?? row.GetValueOrDefault("CompanySize"))?.Trim();
            if (string.IsNullOrWhiteSpace(CompanyService.NormalizeCompanySize(sizeRaw)))
                return $"Fila {checkRowNum}: El Tamaño de la empresa es obligatorio. Indique 1 (Chica), 2 (Mediana) o 3 (Grande).";

            if (string.IsNullOrWhiteSpace(calle)) return $"Fila {checkRowNum}: La Calle de la empresa es obligatoria.";
            if (string.IsNullOrWhiteSpace(numero)) return $"Fila {checkRowNum}: El Número de la dirección es obligatorio.";
            if (string.IsNullOrWhiteSpace(colonia)) return $"Fila {checkRowNum}: La Colonia de la empresa es obligatoria.";
            if (string.IsNullOrWhiteSpace(ciudad)) return $"Fila {checkRowNum}: La Ciudad es obligatoria.";
            if (string.IsNullOrWhiteSpace(estado)) return $"Fila {checkRowNum}: El Estado es obligatorio.";
            if (string.IsNullOrWhiteSpace(codigoPostal)) return $"Fila {checkRowNum}: El Código Postal es obligatorio.";
            if (string.IsNullOrWhiteSpace(contactName)) return $"Fila {checkRowNum}: El Nombre de Contacto es obligatorio.";
            if (string.IsNullOrWhiteSpace(contactEmail)) return $"Fila {checkRowNum}: El Correo de Contacto es obligatorio.";
            if (!contactEmail.Contains('@') || !contactEmail.Contains('.')) return $"Fila {checkRowNum}: El Correo '{contactEmail}' no es válido.";
            if (string.IsNullOrWhiteSpace(contactPhone)) return $"Fila {checkRowNum}: El Teléfono de Contacto es obligatorio.";

            if (!string.IsNullOrWhiteSpace(archiveId))
            {
                if (string.IsNullOrWhiteSpace(pit)) return $"Fila {checkRowNum}: La Clave PIT del convenio es obligatoria (ej. 5.1.2).";
                if (string.IsNullOrWhiteSpace(cia)) return $"Fila {checkRowNum}: El Tipo CIA del convenio es obligatorio (ej. USO COMPARTIDO, CON IES).";
                if (string.IsNullOrWhiteSpace(scope)) return $"Fila {checkRowNum}: El Alcance del convenio es obligatorio (GENERAL o ESPECIFICOS).";
                if (!string.IsNullOrWhiteSpace(expRaw) && ParseExpirationDate(expRaw) == null)
                    return $"Fila {checkRowNum}: La Fecha de Caducidad '{expRaw}' no tiene un formato válido (use día/mes/año, ej. 25/12/2026, o déjela vacía para vigencia indefinida).";
            }
        }
        return null;
    }

    private async Task<Company?> UpsertCompanyRowAsync(Dictionary<string, string> row, int rowNum, BatchImportResultDto result)
    {
        var name = row.GetValueOrDefault("Nombre")?.Trim();
        var legalName = row.GetValueOrDefault("RazonSocial")?.Trim();
        var tradeName = row.GetValueOrDefault("NombreComercial")?.Trim();
        var rfc = row.GetValueOrDefault("RFC")?.Trim();
        var sector = row.GetValueOrDefault("Sector")?.Trim();
        var calle = row.GetValueOrDefault("Calle")?.Trim();
        var numero = row.GetValueOrDefault("Numero")?.Trim();
        var colonia = row.GetValueOrDefault("Colonia")?.Trim();
        var ciudad = row.GetValueOrDefault("Ciudad")?.Trim();
        var estado = row.GetValueOrDefault("Estado")?.Trim();
        var codigoPostal = row.GetValueOrDefault("CodigoPostal")?.Trim();
        var oldAddress = row.GetValueOrDefault("Dirección")?.Trim();
        var contactName = row.GetValueOrDefault("NombreContacto")?.Trim();
        var contactEmail = row.GetValueOrDefault("CorreoContacto")?.Trim().ToLowerInvariant();
        var contactPhone = (row.GetValueOrDefault("TeléfonoContacto") ?? row.GetValueOrDefault("TelefonoContacto"))?.Trim();

        var primaryName = !string.IsNullOrWhiteSpace(name) ? name : (legalName ?? tradeName ?? "Empresa");
        string? cleanRfc = !string.IsNullOrWhiteSpace(rfc) ? rfc.ToUpperInvariant() : null;

        Company? existing = cleanRfc != null ? await _repository.GetByRfcAsync(cleanRfc) : null;
        if (existing == null && !string.IsNullOrWhiteSpace(primaryName))
            existing = await _repository.GetByNameOrLegalNameAsync(primaryName);

        var rawSize = (row.GetValueOrDefault("Tamaño") ?? row.GetValueOrDefault("Tamano") ?? row.GetValueOrDefault("TamanoEmpresa") ?? row.GetValueOrDefault("TamañoEmpresa") ?? row.GetValueOrDefault("CompanySize"))?.Trim();
        var parsedSize = CompanyService.NormalizeCompanySize(rawSize);

        if (existing != null)
        {
            bool modified = false;
            if (string.IsNullOrWhiteSpace(existing.LegalName) && !string.IsNullOrWhiteSpace(legalName)) { existing.LegalName = legalName; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.TradeName) && !string.IsNullOrWhiteSpace(tradeName)) { existing.TradeName = tradeName; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.Rfc) && cleanRfc != null) { existing.Rfc = cleanRfc; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.Sector) && !string.IsNullOrWhiteSpace(sector)) { existing.Sector = sector; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.CompanySize) && !string.IsNullOrWhiteSpace(parsedSize)) { existing.CompanySize = parsedSize; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.Street) && !string.IsNullOrWhiteSpace(calle)) { existing.Street = calle; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.Number) && !string.IsNullOrWhiteSpace(numero)) { existing.Number = numero; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.Colonia) && !string.IsNullOrWhiteSpace(colonia)) { existing.Colonia = colonia; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.City) && !string.IsNullOrWhiteSpace(ciudad)) { existing.City = ciudad; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.State) && !string.IsNullOrWhiteSpace(estado)) { existing.State = estado; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.PostalCode) && !string.IsNullOrWhiteSpace(codigoPostal)) { existing.PostalCode = codigoPostal; modified = true; }
            if (string.IsNullOrWhiteSpace(existing.Address))
            {
                if (!string.IsNullOrWhiteSpace(oldAddress)) { existing.Address = oldAddress; modified = true; }
                else if (!string.IsNullOrWhiteSpace(existing.Street) || !string.IsNullOrWhiteSpace(existing.City))
                {
                    existing.Address = $"{existing.Street} #{existing.Number}, Col. {existing.Colonia}, {existing.City}, {existing.State}, C.P. {existing.PostalCode}".Trim();
                    modified = true;
                }
            }
            if (string.IsNullOrWhiteSpace(existing.ContactPhone) && !string.IsNullOrWhiteSpace(contactPhone)) { existing.ContactPhone = contactPhone; modified = true; }

            if (modified)
            {
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = null;
                await _repository.UpdateAsync(existing);
                result.SuccessCount++;
            }
            else
            {
                result.SkippedCount++;
                result.Skipped.Add($"Fila {rowNum}: Omitida. La empresa '{existing.Name}' ya cuenta con todos los datos registrados.");
            }
            return existing;
        }

        string? compositeAddress = oldAddress;
        if (string.IsNullOrWhiteSpace(compositeAddress) && (!string.IsNullOrWhiteSpace(calle) || !string.IsNullOrWhiteSpace(ciudad)))
            compositeAddress = $"{calle} #{numero}, Col. {colonia}, {ciudad}, {estado}, C.P. {codigoPostal}".Trim();

        var newCompany = new Company
        {
            Name = primaryName,
            LegalName = !string.IsNullOrWhiteSpace(legalName) ? legalName : null,
            TradeName = !string.IsNullOrWhiteSpace(tradeName) ? tradeName : null,
            Rfc = cleanRfc,
            Sector = sector,
            CompanySize = parsedSize,
            Address = compositeAddress,
            Street = calle,
            Number = numero,
            Colonia = colonia,
            City = ciudad,
            State = estado,
            PostalCode = codigoPostal,
            ContactName = contactName!,
            ContactEmail = contactEmail!,
            ContactPhone = contactPhone,
            HasAgreement = false,
            IsActive = true,
            IsVisible = true,
            CreatedBy = null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _repository.AddAsync(newCompany);
        result.SuccessCount++;
        return newCompany;
    }

    private async Task UpsertAgreementForRowAsync(Dictionary<string, string> row, Company? existing)
    {
        var archiveId = (row.GetValueOrDefault("NumeroConvenio") ?? row.GetValueOrDefault("Convenio") ?? row.GetValueOrDefault("Archivo"))?.Trim();
        if (string.IsNullOrWhiteSpace(archiveId) || existing == null) return;

        var expRaw = (row.GetValueOrDefault("FechaCaducidad") ?? row.GetValueOrDefault("Vigencia") ?? row.GetValueOrDefault("FechaExpiracion"))?.Trim();
        var procRaw = (row.GetValueOrDefault("EstadoProceso") ?? row.GetValueOrDefault("Proceso"))?.Trim();
        var pit = (row.GetValueOrDefault("ClavePIT") ?? row.GetValueOrDefault("PIT"))?.Trim();
        var cia = (row.GetValueOrDefault("TipoCIA") ?? row.GetValueOrDefault("CIA"))?.Trim();
        var scope = (row.GetValueOrDefault("AlcanceConvenio") ?? row.GetValueOrDefault("Alcance") ?? row.GetValueOrDefault("Tipo1"))?.Trim();

        var expDate = ParseExpirationDate(expRaw);
        string? procStatus = null;
        if (!string.IsNullOrWhiteSpace(procRaw))
        {
            var pUpper = procRaw.ToUpperInvariant();
            if (pUpper.Contains("RENOV")) procStatus = "EN_RENOVACION";
            else if (pUpper.Contains("CANCEL")) procStatus = "CANCELADO";
        }

        var agreement = await _repository.GetAgreementByArchiveIdAsync(archiveId);
        if (agreement == null)
        {
            agreement = new CompanyAgreement
            {
                ArchiveId = archiveId,
                ExpirationDate = expDate,
                ProcessStatus = procStatus,
                PitCode = !string.IsNullOrWhiteSpace(pit) ? pit : null,
                CiaType = !string.IsNullOrWhiteSpace(cia) ? cia : null,
                IsActive = true,
                IsVisible = true,
                CreatedBy = null,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            await _repository.AddAgreementAsync(agreement, new List<SaveAgreementCompanyItemDto>());
        }
        else
        {
            bool agrModified = false;
            if (!agreement.ExpirationDate.HasValue && expDate.HasValue) { agreement.ExpirationDate = expDate; agrModified = true; }
            if (string.IsNullOrWhiteSpace(agreement.ProcessStatus) && !string.IsNullOrWhiteSpace(procStatus)) { agreement.ProcessStatus = procStatus; agrModified = true; }
            if (string.IsNullOrWhiteSpace(agreement.PitCode) && !string.IsNullOrWhiteSpace(pit)) { agreement.PitCode = pit; agrModified = true; }
            if (string.IsNullOrWhiteSpace(agreement.CiaType) && !string.IsNullOrWhiteSpace(cia)) { agreement.CiaType = cia; agrModified = true; }
            if (agrModified)
            {
                agreement.UpdatedAt = DateTime.UtcNow;
                await _repository.UpdateAgreementAsync(agreement, new List<SaveAgreementCompanyItemDto>());
            }
        }

        await _repository.LinkCompanyToAgreementAsync(agreement.Id, existing.Id, scope);
    }

    private static DateTime? ParseExpirationDate(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return null;

        var clean = rawValue.Trim();
        if (clean.Equals("null", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("indefinido", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("indefinida", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("n/a", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("—") || clean.Equals("-"))
            return null;

        if (double.TryParse(clean, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double oaDate) && oaDate > 30000 && oaDate < 70000)
        {
            try { return DateTime.SpecifyKind(DateTime.FromOADate(oaDate).Date, DateTimeKind.Utc); } catch { }
        }

        string[] formats = { "d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "dd-MM-yyyy", "yyyy-MM-dd", "yyyy/MM/dd", "d/M/yy", "dd/MM/yy" };
        if (DateTime.TryParseExact(clean, formats, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime parsed))
            return DateTime.SpecifyKind(parsed.Date, DateTimeKind.Utc);

        if (DateTime.TryParse(clean, out DateTime genericParsed))
            return DateTime.SpecifyKind(genericParsed.Date, DateTimeKind.Utc);

        return null;
    }
}
