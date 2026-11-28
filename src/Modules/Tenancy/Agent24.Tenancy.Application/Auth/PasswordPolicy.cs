using Agent24.SharedKernel;

namespace Agent24.Tenancy.Application.Auth;

/// <summary>Règles de mot de passe, appliquées à la réinitialisation et à la création du premier compte.</summary>
public static class PasswordPolicy
{
    public const int MinLength = 10;

    /// <summary>Borne haute : le hachage PBKDF2 est coûteux, une entrée géante serait un vecteur de déni de service.</summary>
    public const int MaxLength = 128;

    /// <summary>Retourne l'erreur à afficher, ou <c>null</c> si le mot de passe est acceptable.</summary>
    public static Error? Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength)
        {
            return Error.Validation("auth.weak_password", $"Le mot de passe doit compter au moins {MinLength} caractères.");
        }

        if (password.Length > MaxLength)
        {
            return Error.Validation("auth.weak_password", $"Le mot de passe ne doit pas dépasser {MaxLength} caractères.");
        }

        return null;
    }
}
