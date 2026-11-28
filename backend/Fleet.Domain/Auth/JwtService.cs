using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fleet.Domain.Auth;

public sealed class JwtService : IJwtService
{
    private const int MinSecretBytes = 32; // HS256 pide >= 256 bits

    private static readonly string EncodedHeader =
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes("{\"alg\":\"HS256\",\"typ\":\"JWT\"}"));

    private readonly byte[] _key;
    private readonly string _issuer;
    private readonly TimeSpan _lifetime;
    private readonly TimeProvider _time;

    public JwtService(JwtOptions options, TimeProvider? timeProvider = null)
    {
        _key = Encoding.UTF8.GetBytes(options.Secret);
        if (_key.Length < MinSecretBytes)
            throw new ArgumentException($"El secreto debe tener al menos {MinSecretBytes} bytes.", nameof(options));

        _issuer = options.Issuer;
        _lifetime = options.Lifetime;
        _time = timeProvider ?? TimeProvider.System;
    }

    public string Generate(JwtClaims claims)
    {
        var now = _time.GetUtcNow();
        var payload = new TokenPayload
        {
            Sub = claims.Subject,
            Name = claims.Username,
            Role = claims.Role.ToString(),
            Iss = _issuer,
            Iat = now.ToUnixTimeSeconds(),
            Exp = now.Add(_lifetime).ToUnixTimeSeconds()
        };

        var encodedPayload = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(payload));
        var signingInput = $"{EncodedHeader}.{encodedPayload}";
        var signature = Sign(signingInput);

        return $"{signingInput}.{Base64Url.EncodeToString(signature)}";
    }

    public JwtValidationResult Validate(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return JwtValidationResult.Fail(JwtError.Malformed);

        var parts = token.Split('.');
        if (parts.Length != 3)
            return JwtValidationResult.Fail(JwtError.Malformed);

        // 1. Header: solo aceptamos HS256 (esto bloquea alg:none y downgrade/confusion attacks)
        try
        {
            using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
            if (!header.RootElement.TryGetProperty("alg", out var alg) ||
                alg.ValueKind != JsonValueKind.String ||
                alg.GetString() != "HS256")
                return JwtValidationResult.Fail(JwtError.UnsupportedAlgorithm);
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return JwtValidationResult.Fail(JwtError.Malformed);
        }

        // 2. Firma en tiempo constante, ANTES de confiar en el payload
        byte[] providedSignature;
        try { providedSignature = Base64Url.DecodeFromChars(parts[2]); }
        catch (FormatException) { return JwtValidationResult.Fail(JwtError.Malformed); }

        var expectedSignature = Sign($"{parts[0]}.{parts[1]}");
        if (!CryptographicOperations.FixedTimeEquals(expectedSignature, providedSignature))
            return JwtValidationResult.Fail(JwtError.InvalidSignature);

        // 3. Payload
        TokenPayload? payload;
        try { payload = JsonSerializer.Deserialize<TokenPayload>(Base64Url.DecodeFromChars(parts[1])); }
        catch (Exception e) when (e is FormatException or JsonException)
        { return JwtValidationResult.Fail(JwtError.InvalidPayload); }

        if (payload is null || string.IsNullOrEmpty(payload.Sub) || string.IsNullOrEmpty(payload.Name) ||
            !Enum.TryParse<UserRole>(payload.Role, out var role) || !Enum.IsDefined(role))
            return JwtValidationResult.Fail(JwtError.InvalidPayload);

        if (payload.Iss != _issuer)
            return JwtValidationResult.Fail(JwtError.InvalidIssuer);

        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(payload.Exp);
        if (_time.GetUtcNow() >= expiresAt)
            return JwtValidationResult.Fail(JwtError.Expired);

        return JwtValidationResult.Ok(new JwtPrincipal(payload.Sub, payload.Name, role, expiresAt));
    }

    private byte[] Sign(string signingInput) =>
        HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(signingInput));

    private sealed class TokenPayload
    {
        [JsonPropertyName("sub")] public string Sub { get; set; } = "";
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("role")] public string Role { get; set; } = "";
        [JsonPropertyName("iss")] public string Iss { get; set; } = "";
        [JsonPropertyName("iat")] public long Iat { get; set; }
        [JsonPropertyName("exp")] public long Exp { get; set; }
    }
}