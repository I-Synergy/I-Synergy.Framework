using ISynergy.Framework.AspNetCore.Authentication.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using System.Text.RegularExpressions;

namespace ISynergy.Framework.AspNetCore.Authentication.Validators;

[TestClass]
public class IdentityPasswordValidatorTests
{
    private static readonly UserManager<IdentityUser> manager = new(
        new Mock<IUserStore<IdentityUser>>().Object,
        Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
        null!,
        [],
        [],
        null!,
        new IdentityErrorDescriber(),
        null!,
        NullLogger<UserManager<IdentityUser>>.Instance);

    [TestMethod]
    public async Task ValidateAsync_PasswordShorterThanConfiguredLength_Fails()
    {
        var validator = CreateValidator(new IdentityPasswordOptions { RequiredLength = 12 });

        var result = await validator.ValidateAsync(manager, new IdentityUser(), "Abcdefgh1!");

        Assert.IsFalse(result.Succeeded);
        CollectionAssert.Contains(result.Errors.Select(e => e.Code).ToList(), "PasswordTooShort");
    }

    [TestMethod]
    public async Task ValidateAsync_PasswordMeetingConfiguredLength_Succeeds()
    {
        var validator = CreateValidator(new IdentityPasswordOptions { RequiredLength = 12 });

        var result = await validator.ValidateAsync(manager, new IdentityUser(), "Abcdefghijk1!");

        Assert.IsTrue(result.Succeeded);
    }

    [TestMethod]
    public async Task ValidateAsync_ConfiguredRequireNonAlphanumeric_FailsWithoutSymbol()
    {
        var validator = CreateValidator(new IdentityPasswordOptions { RequireNonAlphanumeric = true });

        var result = await validator.ValidateAsync(manager, new IdentityUser(), "Abcdefgh123");

        Assert.IsFalse(result.Succeeded);
        CollectionAssert.Contains(result.Errors.Select(e => e.Code).ToList(), "PasswordRequiresNonAlphanumeric");
    }

    [TestMethod]
    public async Task ValidateAsync_ConfiguredRegexNotMatched_FailsWithRequirementsError()
    {
        var validator = CreateValidator(new IdentityPasswordOptions
        {
            RequiredRegexMatch = new Regex("^[A-Z]", RegexOptions.None, TimeSpan.FromSeconds(1))
        });

        var result = await validator.ValidateAsync(manager, new IdentityUser(), "1Abcdefgh!");

        Assert.IsFalse(result.Succeeded);
        CollectionAssert.Contains(result.Errors.Select(e => e.Code).ToList(), "PasswordRequirementsFailed");
    }

    private static IdentityPasswordValidator<IdentityUser> CreateValidator(IdentityPasswordOptions options) =>
        new(Microsoft.Extensions.Options.Options.Create(options));
}
