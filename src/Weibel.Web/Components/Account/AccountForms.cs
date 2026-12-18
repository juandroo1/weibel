using System.ComponentModel.DataAnnotations;

namespace Weibel.Web.Components.Account;

/// <summary>Fields of the sign-in (AK-1.2).</summary>
public sealed class SignInInput
{
    [Required(ErrorMessage = "Bitte die E-Mail-Adresse eingeben.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bitte das Passwort eingeben.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Fields of the first setup (AK-1.4).</summary>
public sealed class SetupInput
{
    [Required(ErrorMessage = "Bitte die E-Mail-Adresse eingeben.")]
    [EmailAddress(ErrorMessage = "Bitte eine gültige E-Mail-Adresse eingeben.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bitte ein Passwort eingeben.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bitte das Passwort wiederholen.")]
    [Compare(nameof(Password), ErrorMessage = "Die beiden Passwörter sind nicht gleich.")]
    public string Repeat { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bitte den Einrichtungscode eingeben.")]
    public string Code { get; set; } = string.Empty;
}

/// <summary>Fields of «Passwort ändern» and «Passwort festlegen» (AK-1.5, AK-2.4); the current one only for changing.</summary>
public sealed class PasswordInput
{
    public string Current { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bitte ein neues Passwort eingeben.")]
    public string Next { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bitte das neue Passwort wiederholen.")]
    [Compare(nameof(Next), ErrorMessage = "Die beiden Passwörter sind nicht gleich.")]
    public string Repeat { get; set; } = string.Empty;
}

/// <summary>Fields of a new account in the administration (AK-2.2).</summary>
public sealed class CreateAccountInput
{
    [Required(ErrorMessage = "Bitte die E-Mail-Adresse eingeben.")]
    [EmailAddress(ErrorMessage = "Bitte eine gültige E-Mail-Adresse eingeben.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Administrator instead of user; by default user.</summary>
    public bool Administrator { get; set; }
}

/// <summary>A code of the authenticator app or a recovery code (AK-8.1 to AK-8.4).</summary>
public sealed class CodeInput
{
    [Required(ErrorMessage = "Bitte den Code eingeben.")]
    public string Code { get; set; } = string.Empty;
}

/// <summary>A pasted API key (AK-3.1); never shown again after saving.</summary>
public sealed class ApiKeyInput
{
    [Required(ErrorMessage = "Bitte den API-Schlüssel einfügen.")]
    public string Key { get; set; } = string.Empty;
}

/// <summary>Model and cost limit in the account (AK-4.1, AK-4.6); the cost as text, read with a dot or a comma.</summary>
public sealed class ModelSettingsInput
{
    public string Model { get; set; } = Weibel.Web.Accounts.WeibelModels.Sonnet;

    public string? MaxCostUsd { get; set; }
}
