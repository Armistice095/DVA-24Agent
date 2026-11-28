using Agent24.Application.Abstractions.Tenancy;
using Agent24.SharedKernel;
using Agent24.Tenancy.Application.Auth;
using Agent24.Tenancy.Contracts.Auth;

namespace Agent24.Api;

/// <summary>
/// Endpoints d'authentification. Ils appellent <see cref="IAuthService"/> directement, sans dispatcher :
/// ils s'exécutent avant que le tenant soit connu, et le pipeline du dispatcher exige un tenant résolu.
/// </summary>
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth");

        group.MapPost("/login", async (LoginRequest request, IAuthService auth, CancellationToken ct) =>
        {
            var result = await auth.LoginAsync(request.Email, request.Password, ct);
            return result.IsSuccess
                ? Results.Ok(new LoginResponse(
                    result.Value.AccessToken,
                    result.Value.RefreshToken,
                    result.Value.ExpiresAt,
                    result.Value.TenantId.ToString(),
                    result.Value.UserId.ToString(),
                    result.Value.Role.ToString()))
                : ToProblem(result.Error);
        });

        group.MapPost("/refresh", async (RefreshTokenRequest request, IAuthService auth, CancellationToken ct) =>
        {
            var result = await auth.RefreshAsync(request.RefreshToken, ct);
            return result.IsSuccess
                ? Results.Ok(new RefreshTokenResponse(
                    result.Value.AccessToken,
                    result.Value.RefreshToken,
                    result.Value.ExpiresAt))
                : ToProblem(result.Error);
        });

        // Toujours 202, que l'e-mail existe ou non : le jeton part par e-mail, il n'est jamais dans la réponse.
        group.MapPost("/forgot-password", async (ForgotPasswordRequest request, IAuthService auth, CancellationToken ct) =>
        {
            await auth.ForgotPasswordAsync(request.Email, ct);
            return Results.Accepted(value: new { message = "Si ce compte existe, un lien de réinitialisation a été envoyé." });
        });

        group.MapPost("/reset-password", async (ResetPasswordRequest request, IAuthService auth, CancellationToken ct) =>
        {
            var result = await auth.ResetPasswordAsync(request.Token, request.NewPassword, ct);
            return result.IsSuccess ? Results.NoContent() : ToProblem(result.Error);
        });

        // Vérifie de bout en bout : jeton valide, claims lues, tenant résolu par le middleware.
        group.MapGet("/me", (HttpContext http, ITenantContext tenant) => Results.Ok(new
        {
            userId = http.User.FindFirst("sub")?.Value,
            email = http.User.FindFirst("email")?.Value,
            role = http.User.FindFirst("role")?.Value,
            tenantId = tenant.TenantId,
        })).RequireAuthorization();

        return app;
    }

    private static IResult ToProblem(Error error) =>
        Results.Json(
            new { code = error.Code, message = error.Message },
            statusCode: error.Type switch
            {
                ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
                ErrorType.Forbidden => StatusCodes.Status403Forbidden,
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest,
            });
}
