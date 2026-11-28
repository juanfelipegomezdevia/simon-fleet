using Fleet.Domain.Auth;
using Xunit;

namespace Fleet.Tests.Auth;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var hash = _hasher.Hash("Admin123!");
        Assert.True(_hasher.Verify("Admin123!", hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hash = _hasher.Hash("Admin123!");
        Assert.False(_hasher.Verify("otra", hash));
    }

    [Fact]
    public void Hash_SamePasswordTwice_ProducesDifferentHashes()
    {
        Assert.NotEqual(_hasher.Hash("Admin123!"), _hasher.Hash("Admin123!"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("basura")]
    [InlineData("1.!!!.???")]
    [InlineData("0.AAAA.AAAA")]
    public void Verify_MalformedHash_ReturnsFalse(string badHash)
    {
        Assert.False(_hasher.Verify("Admin123!", badHash));
    }
}s