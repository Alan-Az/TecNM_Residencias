using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TecNM.Residency.Common;

namespace TecNM.Residency.Auth;

// This transient credential is physically deleted on redemption, including when two replicas race.
public sealed class LoginControlCompletion
{
    public string LookupHash { get; set; } = "";
    public byte[] Payload { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
}

public sealed class LoginControlCompletionConfiguration : IEntityTypeConfiguration<LoginControlCompletion>
{
    public void Configure(EntityTypeBuilder<LoginControlCompletion> builder)
    {
        builder.ToTable("login_control_completions");
        builder.HasKey(row => row.LookupHash);
        builder.Property(row => row.LookupHash).HasColumnName("lookup_hash").HasMaxLength(64);
        builder.Property(row => row.Payload).HasColumnName("encrypted_payload");
        builder.Property(row => row.ExpiresAt).HasColumnName("expires_at");
        builder.HasIndex(row => row.ExpiresAt);
    }
}

public sealed class LoginControlCompletionStore(AppDbContext db)
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private sealed record Envelope(AuthTokenResponseDto? Data, string? Error, int Status);

    public async Task<string> IssueAsync(Result<AuthTokenResponseDto> result, CancellationToken ct)
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var expires = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeMilliseconds());
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(new Envelope(result.Data, result.ErrorMessage, result.StatusCode ?? 400));
        var payload = new byte[NonceSize + TagSize + plaintext.Length];
        RandomNumberGenerator.Fill(payload.AsSpan(0, NonceSize));
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(payload.AsSpan(0, NonceSize), plaintext, payload.AsSpan(NonceSize + TagSize),
            payload.AsSpan(NonceSize, TagSize), ExpiryBytes(expires.UtcDateTime));
        db.Set<LoginControlCompletion>().Add(new()
        {
            LookupHash = Convert.ToHexString(SHA256.HashData(key)),
            Payload = payload,
            ExpiresAt = expires.UtcDateTime
        });
        await db.SaveChangesAsync(ct);
        return Convert.ToHexString(key).ToLowerInvariant();
    }

    public async Task<Result<AuthTokenResponseDto>?> ConsumeAsync(string cookie, CancellationToken ct)
    {
        if (cookie.Length != 64 || !cookie.All(Uri.IsHexDigit)) return null;
        var key = Convert.FromHexString(cookie);
        var row = await db.Set<LoginControlCompletion>().FindAsync([Convert.ToHexString(SHA256.HashData(key))], ct);
        if (row == null) return null;
        db.Remove(row);
        try
        {
            // EF checks the deleted row count before the payload can leave this request.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
        if (row.ExpiresAt <= DateTime.UtcNow || row.Payload.Length < NonceSize + TagSize) return null;
        var plaintext = new byte[row.Payload.Length - NonceSize - TagSize];
        using var aes = new AesGcm(key, TagSize);
        try
        {
            aes.Decrypt(row.Payload.AsSpan(0, NonceSize), row.Payload.AsSpan(NonceSize + TagSize),
                row.Payload.AsSpan(NonceSize, TagSize), plaintext, ExpiryBytes(row.ExpiresAt));
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
        var envelope = JsonSerializer.Deserialize<Envelope>(plaintext)!;
        return envelope.Data is not null ? Result<AuthTokenResponseDto>.Success(envelope.Data)
            : Result<AuthTokenResponseDto>.Failure(envelope.Error!, envelope.Status);
    }

    private static byte[] ExpiryBytes(DateTime expiresAt) =>
        Encoding.ASCII.GetBytes(expiresAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
}
