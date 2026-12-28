namespace Harrys.Api.Common.Security;

public sealed record PasswordValidationResult(bool IsValid, string? ErrorMessage)
{
    public static PasswordValidationResult Success { get; } = new(true, null);

    public static PasswordValidationResult Fail(string message) => new(false, message);
}

/// <summary>
/// Validates password rules per RN-02, PS-06, and PS-14 without composition rules.
/// </summary>
public static class PasswordPolicyValidator
{
    public const int ClienteMinLength = 8;
    public const int AdminMinLength = 16;
    public const int MaxLength = 128;

    public static PasswordValidationResult Validate(
        string? password,
        string role,
        string? username = null,
        string? email = null)
    {
        var isAdmin = string.Equals(role, "ADMIN", StringComparison.OrdinalIgnoreCase);
        var minLength = isAdmin ? AdminMinLength : ClienteMinLength;

        if (string.IsNullOrWhiteSpace(password) || password.Length < minLength || password.Length > MaxLength)
        {
            return PasswordValidationResult.Fail(
                $"La contraseña debe tener entre {minLength} y {MaxLength} caracteres.");
        }

        var trimmedPassword = password.Trim();
        var trimmedUsername = username?.Trim();
        if (!string.IsNullOrEmpty(trimmedUsername) &&
            string.Equals(trimmedPassword, trimmedUsername, StringComparison.OrdinalIgnoreCase))
        {
            return PasswordValidationResult.Fail(
                "La contraseña no puede ser igual al nombre de usuario.");
        }

        var trimmedEmail = email?.Trim();
        if (!string.IsNullOrEmpty(trimmedEmail) &&
            string.Equals(trimmedPassword, trimmedEmail, StringComparison.OrdinalIgnoreCase))
        {
            return PasswordValidationResult.Fail(
                "La contraseña no puede ser igual al correo electrónico.");
        }

        if (CommonPasswordsCatalog.Contains(password))
        {
            return PasswordValidationResult.Fail(
                "La contraseña elegida es demasiado común. Elige una más segura.");
        }

        return PasswordValidationResult.Success;
    }
}
