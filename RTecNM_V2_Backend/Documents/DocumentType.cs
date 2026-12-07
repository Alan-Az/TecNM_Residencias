namespace TecNM.Residency.Documents;

public static class DocumentType
{
    public const string Solicitud = "solicitud";
    public const string CartaPresentacion = "carta_presentacion";
    public const string CartaAceptacion = "carta_aceptacion";
    public const string CartaAprobacion = "carta_aprobacion";
    public const string Anteproyecto = "anteproyecto";
    public const string Dictamen = "dictamen";
    public const string ManualUsuario = "manual_usuario";
    public const string ManualTecnico = "manual_tecnico";
    public const string Libranza = "libranza";
    public const string ConstanciaAcreditacion = "constancia_acreditacion";
    public const string Formato29 = "formato_29";
    public const string Formato29V2 = "formato_29v2";
    public const string Formato30 = "formato_30";
    public const string CartaTerminacion = "carta_terminacion";
    public const string Avance1 = "avance_1";
    public const string Avance2 = "avance_2";
    public const string ProyectoFinal = "proyecto_final";
    public const string Otro = "otro";

    public static readonly HashSet<string> ValidTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        Solicitud,
        CartaAceptacion,
        CartaAprobacion,
        Dictamen,
        ManualUsuario,
        ManualTecnico,
        Libranza,
        ConstanciaAcreditacion,
        Formato29,
        Formato29V2,
        Formato30,
        CartaTerminacion,
        Avance1,
        Avance2,
        ProyectoFinal,
        Otro
    };

    public static readonly HashSet<string> OmittedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        Anteproyecto,
        CartaPresentacion
    };

    public static bool IsAdvanceType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type)) return false;
        var t = type.Trim().ToLowerInvariant();
        return t.StartsWith("avance_") && int.TryParse(t.Substring(7), out var num) && num >= 1;
    }

    public static int? GetAdvanceNumber(string? type)
    {
        if (string.IsNullOrWhiteSpace(type)) return null;
        var t = type.Trim().ToLowerInvariant();
        if (t.StartsWith("avance_") && int.TryParse(t.Substring(7), out var num) && num >= 1)
        {
            return num;
        }
        return null;
    }

    public static bool IsValid(string type)
    {
        if (string.IsNullOrWhiteSpace(type)) return false;
        if (ValidTypes.Contains(type)) return true;
        return IsAdvanceType(type);
    }

    public static bool IsOmitted(string type) => OmittedTypes.Contains(type);

    public static bool IsGradableType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type)) return false;
        var t = type.Trim().ToLowerInvariant();
        return t == Formato29 ||
               t == Formato29V2 ||
               t == Formato30 ||
               t == ProyectoFinal ||
               IsAdvanceType(t);
    }
}
