using System.Security.Claims;
using System.Text.Encodings.Web;
using Fleet.Domain.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Fleet.Api.Auth;

public sealed class JwtAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IJwtService jwt)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ManualJwt";
    private const string BearerPrefix = "Bearer ";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();

        // Sin encabezado o con otro esquema: no es un fallo, simplemente no hay sesión
        if (string.IsNullOrWhiteSpace(header) ||
            !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(AuthenticateResult.NoResult());

        var token = header[BearerPrefix.Length..].Trim();
        var result = jwt.Validate(token);

        if (!result.IsValid)
            return Task.FromResult(AuthenticateResult.Fail($"Token inválido: {result.Error}"));

        var p = result.Principal!;
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, p.Subject),
            new Claim(ClaimTypes.Name, p.Username),
            new Claim(ClaimTypes.Role, p.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}