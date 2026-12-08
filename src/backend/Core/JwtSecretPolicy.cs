using System.Text;

namespace TecNM.Residency.Common;

public static class JwtSecretPolicy
{
    public static bool IsValid(string? secret) =>
        !string.IsNullOrWhiteSpace(secret) && Encoding.UTF8.GetByteCount(secret) >= 32 &&
        secret is not ("CHANGE_ME_VIA_ENV_MIN_32_CHARACTERS_LONG" or
            "CAMBIA_ESTE_SECRETO_JWT_MINIMO_32_CARACTERES_2026" or
            "super_secret_jwt_key_min_32_chars_long_2026_tecnm" or
            "dev_local_jwt_secret_key_min_32_chars_long_2026_tecnm" or
            "dev_local_jwt_secret_min_32_chars_long_2026");
}
