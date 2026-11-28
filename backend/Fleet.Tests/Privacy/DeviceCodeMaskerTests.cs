using Fleet.Domain.Auth;
using Fleet.Domain.Privacy;
using Xunit;

namespace Fleet.Tests.Privacy;

public class DeviceCodeMaskerTests
{
    [Fact]
    public void Mask_StandardCode_HidesMiddleSegment() =>
        Assert.Equal("DEV-****-XC54", DeviceCodeMasker.Mask("DEV-7F3A-XC54"));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("SINGUIONES")]
    [InlineData("A-B")]
    [InlineData("A-B-C-D")]
    public void Mask_UnexpectedFormat_HidesEverything(string code) =>
        Assert.Equal("****", DeviceCodeMasker.Mask(code));

    [Fact]
    public void ForRole_Admin_SeesRealCode() =>
        Assert.Equal("DEV-7F3A-XC54", DeviceCodeMasker.ForRole("DEV-7F3A-XC54", UserRole.Admin));

    [Fact]
    public void ForRole_User_SeesMaskedCode() =>
        Assert.Equal("DEV-****-XC54", DeviceCodeMasker.ForRole("DEV-7F3A-XC54", UserRole.User));

    [Fact]
    public void Mask_NeverContainsOriginalMiddleSegment() =>
        Assert.DoesNotContain("7F3A", DeviceCodeMasker.Mask("DEV-7F3A-XC54"));
}