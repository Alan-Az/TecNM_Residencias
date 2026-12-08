namespace TecNM.Residency.Auth;

internal static class CareerHeadRole
{
    internal const string Conflict = "El jefe de carrera debe tener un solo rol y no puede ser superadministrador.";
    internal static bool IsCode(string? code) =>
        code?.Trim().ToLowerInvariant().Replace("_", "") is "careerhead" or "jefecarrera";
}

internal sealed class RoleAssignmentException(string message) : Exception(message);
