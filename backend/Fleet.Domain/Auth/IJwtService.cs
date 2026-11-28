namespace Fleet.Domain.Auth;

public interface IJwtService
{
    string Generate(JwtClaims claims);
    JwtValidationResult Validate(string? token);
}