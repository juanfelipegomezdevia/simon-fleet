namespace Fleet.Domain.Auth;

public sealed record JwtClaims(string Subject, string Username, UserRole Role);

public sealed record JwtPrincipal(
    string Subject,
    string Username,
    UserRole Role,
    DateTimeOffset ExpiresAt);

public enum JwtError
{
    None,
    Malformed,
    UnsupportedAlgorithm,
    InvalidSignature,
    InvalidPayload,
    InvalidIssuer,
    Expired
}

public sealed record JwtValidationResult(bool IsValid, JwtError Error, JwtPrincipal? Principal)
{
    public static JwtValidationResult Ok(JwtPrincipal p) => new(true, JwtError.None, p);
    public static JwtValidationResult Fail(JwtError e) => new(false, e, null);
}