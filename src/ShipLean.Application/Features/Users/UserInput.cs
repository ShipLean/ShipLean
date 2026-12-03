using ShipLean.Contracts.Errors;
using ShipLean.Core.People;

namespace ShipLean.Application.Features.Users;

// The rules for an email and a name typed by a person.
public static class UserInput
{
    public const int MaxEmail = 254;

    public static string RequireEmail(string? value)
    {
        var email = value?.Trim() ?? string.Empty;
        var at = email.IndexOf('@');
        if (at <= 0 || at == email.Length - 1 || email.Any(char.IsWhiteSpace) || email.IndexOf('@', at + 1) >= 0)
        {
            throw ApiException.Validation("Enter an email address such as name@example.com.");
        }
        return email.Length > MaxEmail ? throw ApiException.Validation($"The email can have at most {MaxEmail} characters.") : email;
    }

    // A name a sign-in brings (the proxy's name header, Google's profile name) when the name rules accept it, else null. A
    // handle such as "joel.dickson" is tidied to "Joel Dickson" (DisplayName.FromHandle).
    public static string? UsableName(string? value)
        => DisplayName.Problem(value) is null ? DisplayName.FromHandle(value!) : null;

    // The name for a user who arrives without one: the part of the email before the @, tidied ("joel.dickson" -> "Joel Dickson").
    public static string NameFromEmail(string cleanEmail) => DisplayName.FromHandle(EmailPrefix(cleanEmail));

    // The part of an email before the @ as it is, which is what a user who arrived without a name was called before names
    // were tidied. Control and invisible formatting characters are dropped and the rest cut to the name limit, so it is always
    // a valid name.
    public static string EmailPrefix(string cleanEmail)
    {
        var local = new string(cleanEmail[..cleanEmail.IndexOf('@')]
            .Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray());
        local = local.Length > DisplayName.MaxLength ? local[..DisplayName.MaxLength] : local;
        return DisplayName.Problem(local) is null ? local.Trim() : "User";
    }

    public static string RequireName(string? value)
        => DisplayName.Problem(value) is { } problem ? throw ApiException.Validation(problem) : value!.Trim();
}
