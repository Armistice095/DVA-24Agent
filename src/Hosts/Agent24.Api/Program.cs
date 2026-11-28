using System.Text;
using Agent24.Api;
using Agent24.CompositionRoot;
using Agent24.Infrastructure.Core.Auth;
using Agent24.Infrastructure.Core.Observability;
using Agent24.Infrastructure.Core.Tenancy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

// Commandes de développement (db:migrate, db:seed) : exécutées puis on quitte, sans démarrer le serveur.
if (DevCommands.IsDevCommand(args))
{
    await DevCommands.RunAsync(args);
    return;
}

var builder = WebApplication.CreateBuilder(args);

// Logs Serilog (console + Seq) et traces OpenTelemetry : en premier, pour couvrir tout le démarrage.
builder.AddAgent24Observability("agent24-api");

builder.Services.AddAgent24Modules(builder.Configuration);

// Authentification JWT. Mêmes paramètres (section « Jwt ») que ceux utilisés pour signer les jetons dans le module
// Tenancy. Sans clé valide, l'API refuse de démarrer plutôt que de signer avec une clé faible.
var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
jwt.EnsureValid();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Les claims gardent leurs noms courts (sub, email, role, tenant_id) : pas de conversion en URI longues.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
builder.Services.AddAuthorization();

// /health/live : le processus répond. /health/ready : PostgreSQL répond.
builder.Services.AddAgent24HealthChecks();

var app = builder.Build();

// Premier du pipeline : mesure toute la requête.
app.UseAgent24RequestLogging();

app.UseAuthentication();
app.UseAuthorization();

// À placer après l'authentification : résout le tenant depuis la claim « tenant_id » du JWT.
app.UseTenantResolution();

// Après la résolution du tenant : TenantId, CorrelationId et UserId dans tous les logs de la requête.
app.UseRequestLogContext();

app.MapAuthEndpoints();

app.MapGet("/", () => Results.Ok(new { name = "24Agent API", by = "DVA Labs" }));
app.MapAgent24HealthChecks();

app.Run();
