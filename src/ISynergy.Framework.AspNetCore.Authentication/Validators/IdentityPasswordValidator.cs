using ISynergy.Framework.AspNetCore.Authentication.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.AspNetCore.Authentication.Validators;

/// <summary>
/// Class IdentityPasswordValidator.
/// Implements the <see cref="PasswordValidator{TUser}" />
/// </summary>
/// <typeparam name="TUser">The type of the t user.</typeparam>
/// <seealso cref="PasswordValidator{TUser}" />
public class IdentityPasswordValidator<TUser> : PasswordValidator<TUser>
    where TUser : class
{
    /// <summary>
    /// The options
    /// </summary>
    private readonly IdentityPasswordOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="IdentityPasswordValidator{TUser}"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    public IdentityPasswordValidator(IOptions<IdentityPasswordOptions> options)
    {
        this.options = options?.Value ?? new IdentityPasswordOptions();
    }

    /// <summary>
    /// validate as an asynchronous operation.
    /// </summary>
    /// <param name="manager">The manager.</param>
    /// <param name="user">The user.</param>
    /// <param name="password">The password.</param>
    /// <returns>IdentityResult.</returns>
    public override async Task<IdentityResult> ValidateAsync(UserManager<TUser> manager, TUser user, string? password)
    {
        var result = await base.ValidateAsync(manager, user, password).ConfigureAwait(false);

        if (!result.Succeeded)
            return result;

        // The base validator reads the password rules of the UserManager's IdentityOptions only. Enforce the rules
        // configured on this validator as well, so the stricter of the two applies.
        var policyErrors = ValidatePolicy(password ?? string.Empty);
        if (policyErrors.Count > 0)
            return IdentityResult.Failed([.. policyErrors]);

        if (options.RequiredRegexMatch is null || (password is not null && options.RequiredRegexMatch.IsMatch(password)))
            return IdentityResult.Success;

        // The error description is produced inline; IdentityErrorDescriber cannot be injected without a
        // constructor change, so this remains local to the validator.
        var error = new IdentityError()
        {
            Code = "PasswordRequirementsFailed",
            Description = "Password does not comply with requirements."
        };

        return IdentityResult.Failed(error);
    }

    /// <summary>
    /// Checks the password against the rules of <see cref="IdentityPasswordOptions"/> (the <see cref="PasswordOptions"/> base).
    /// The error codes match the ones <see cref="PasswordValidator{TUser}"/> uses.
    /// </summary>
    /// <param name="password">The password to check.</param>
    /// <returns>The errors found; empty when the password meets every configured rule.</returns>
    private List<IdentityError> ValidatePolicy(string password)
    {
        var errors = new List<IdentityError>();

        if (password.Length < options.RequiredLength)
            errors.Add(new IdentityError { Code = "PasswordTooShort", Description = $"Passwords must be at least {options.RequiredLength} characters." });

        if (options.RequiredUniqueChars > 1 && password.Distinct().Count() < options.RequiredUniqueChars)
            errors.Add(new IdentityError { Code = "PasswordRequiresUniqueChars", Description = $"Passwords must use at least {options.RequiredUniqueChars} different characters." });

        if (options.RequireNonAlphanumeric && password.All(char.IsLetterOrDigit))
            errors.Add(new IdentityError { Code = "PasswordRequiresNonAlphanumeric", Description = "Passwords must have at least one non alphanumeric character." });

        if (options.RequireLowercase && !password.Any(char.IsLower))
            errors.Add(new IdentityError { Code = "PasswordRequiresLower", Description = "Passwords must have at least one lowercase ('a'-'z')." });

        if (options.RequireUppercase && !password.Any(char.IsUpper))
            errors.Add(new IdentityError { Code = "PasswordRequiresUpper", Description = "Passwords must have at least one uppercase ('A'-'Z')." });

        if (options.RequireDigit && !password.Any(char.IsDigit))
            errors.Add(new IdentityError { Code = "PasswordRequiresDigit", Description = "Passwords must have at least one digit ('0'-'9')." });

        return errors;
    }
}
