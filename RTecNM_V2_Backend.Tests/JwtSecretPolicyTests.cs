using TecNM.Residency.Common;

namespace RTecNM_V2_Backend.Tests;

public class JwtSecretPolicyTests
{
    [Fact]
    public void RejectsMissingShortAndKnownSecrets()
    {
        foreach (var secret in new string?[] { null, "", "   ", "short", "CHANGE_ME_VIA_ENV_MIN_32_CHARACTERS_LONG", "CAMBIA_ESTE_SECRETO_JWT_MINIMO_32_CARACTERES_2026", "super_secret_jwt_key_min_32_chars_long_2026_tecnm", "dev_local_jwt_secret_key_min_32_chars_long_2026_tecnm", "dev_local_jwt_secret_min_32_chars_long_2026" })
            Assert.False(JwtSecretPolicy.IsValid(secret));
    }

    [Fact]
    public void RequiresAtLeast32Utf8Bytes()
    {
        Assert.False(JwtSecretPolicy.IsValid(new string('é', 15)));
        Assert.True(JwtSecretPolicy.IsValid(new string('é', 16)));
        Assert.True(JwtSecretPolicy.IsValid(Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))));
    }
}
