using Microsoft.AspNetCore.Identity;

namespace Weibel.Web.Accounts;

/// <summary>The messages of identity that a person can see, in German.</summary>
public sealed class GermanIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Das hat nicht geklappt. Bitte erneut versuchen.");

    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Das Konto wurde inzwischen geändert. Bitte die Seite neu laden.");

    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Das bisherige Passwort stimmt nicht.");

    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Der Link ist nicht mehr gültig.");

    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "Bitte eine gültige E-Mail-Adresse eingeben.");

    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "Bitte eine gültige E-Mail-Adresse eingeben.");

    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Für diese E-Mail-Adresse gibt es schon ein Konto.");

    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Für diese E-Mail-Adresse gibt es schon ein Konto.");

    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Das Passwort braucht mindestens {length} Zeichen.");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
