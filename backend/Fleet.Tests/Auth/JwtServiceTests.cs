using System.Buffers.Text;
using System.Text;
using Fleet.Domain.Auth;
using Xunit;

namespace Fleet.Tests.Auth;

public class JwtServiceTests
{
    private const string Secret = "una-clave-de-prueba-de-al-menos-32-bytes!!";

    private sealed class FakeTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static (JwtService svc, FakeTime time) Create(string secret = Secret, TimeSpan? lifetime = null)
    {
        var time = new FakeTime(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
        var svc = new JwtService(new JwtOptions { Secret = secret, Lifetime = lifetime ?? TimeSpan.FromHours(1) }, time);
        return (svc, time);
    }

    private static readonly JwtClaims AdminClaims = new("1", "admin", UserRole.Admin);

    [Fact]
    public void Generate_ThenValidate_ReturnsSameClaims()
    {
        var (svc, _) = Create();

        var result = svc.Validate(svc.Generate(AdminClaims));

        Assert.True(result.IsValid);
        Assert.Equal("1", result.Principal!.Subject);
        Assert.Equal("admin", result.Principal.Username);
        Assert.Equal(UserRole.Admin, result.Principal.Role);
    }

    [Fact]
    public void Validate_ExpiredToken_Fails()
    {
        var (svc, time) = Create(lifetime: TimeSpan.FromMinutes(5));
        var token = svc.Generate(AdminClaims);

        time.Now = time.Now.AddMinutes(5);

        var result = svc.Validate(token);
        Assert.False(result.IsValid);
        Assert.Equal(JwtError.Expired, result.Error);
    }

    [Fact]
    public void Validate_TokenStillValidBeforeExpiry()
    {
        var (svc, time) = Create(lifetime: TimeSpan.FromMinutes(5));
        var token = svc.Generate(AdminClaims);

        time.Now = time.Now.AddMinutes(4);

        Assert.True(svc.Validate(token).IsValid);
    }

    [Fact]
    public void Validate_TamperedPayload_FailsSignature()
    {
        var (svc, _) = Create();
        var parts = svc.Generate(new JwtClaims("2", "user", UserRole.User)).Split('.');

        // Escalada de privilegios: cambiar el rol sin re-firmar
        var forged = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(parts[1]))
            .Replace("\"User\"", "\"Admin\"");
        var token = $"{parts[0]}.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes(forged))}.{parts[2]}";

        var result = svc.Validate(token);
        Assert.Equal(JwtError.InvalidSignature, result.Error);
    }

    [Fact]
    public void Validate_WrongSecret_FailsSignature()
    {
        var (issuer, _) = Create();
        var (validator, _) = Create(secret: "otra-clave-totalmente-distinta-de-32-bytes!");

        var result = validator.Validate(issuer.Generate(AdminClaims));

        Assert.Equal(JwtError.InvalidSignature, result.Error);
    }

    [Fact]
    public void Validate_AlgNone_IsRejected()
    {
        var (svc, _) = Create();
        var parts = svc.Generate(AdminClaims).Split('.');
        var noneHeader = Base64Url.EncodeToString(Encoding.UTF8.GetBytes("{\"alg\":\"none\",\"typ\":\"JWT\"}"));

        var result = svc.Validate($"{noneHeader}.{parts[1]}.");

        Assert.Equal(JwtError.UnsupportedAlgorithm, result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("a.b")]
    [InlineData("a.b.c.d")]
    [InlineData("!!!.???.***")]
    public void Validate_MalformedToken_Fails(string? token)
    {
        var (svc, _) = Create();

        var result = svc.Validate(token);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Constructor_ShortSecret_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(secret: "corta"));
    }
}