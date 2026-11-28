namespace Agent24.Tenancy.Contracts.Auth;

/// <summary>Requête de connexion.</summary>
public sealed record LoginRequest(string Email, string Password);

/// <summary>Réponse de connexion : jeton d'accès et jeton de rafraîchissement.</summary>
public sealed record LoginResponse(string AccessToken, string RefreshToken, DateTime ExpiresAt, string TenantId, string UserId, string Role);

/// <summary>Requête de rafraîchissement de jeton.</summary>
public sealed record RefreshTokenRequest(string RefreshToken);

/// <summary>Réponse de rafraîchissement.</summary>
public sealed record RefreshTokenResponse(string AccessToken, string RefreshToken, DateTime ExpiresAt);

/// <summary>Requête de réinitialisation de mot de passe (mot de passe oublié) : le jeton part par e-mail, jamais dans la réponse.</summary>
public sealed record ForgotPasswordRequest(string Email);

/// <summary>Requête de choix d'un nouveau mot de passe avec le jeton reçu par e-mail.</summary>
public sealed record ResetPasswordRequest(string Token, string NewPassword);
