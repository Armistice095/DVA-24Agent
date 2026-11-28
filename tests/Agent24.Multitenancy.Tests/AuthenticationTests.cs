using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using Agent24.Tenancy.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Agent24.Multitenancy.Tests;

/// <summary>
/// CS-M0.4 : un utilisateur se connecte et obtient un JWT portant son tenant_id, contre une vraie base
/// avec le rôle applicatif restreint (RLS active, résolution du tenant par les fonctions SECURITY DEFINER).
/// </summary>
public class AuthenticationTests(TenancyDatabaseFixture fixture) : IClassFixture<TenancyDatabaseFixture>
{
    [Fact]
    public async Task Login_retourne_un_JWT_signe_portant_le_tenant_id_de_l_utilisateur()
    {
        var a = await fixture.SeedTenantAsync("a");
        var b = await fixture.SeedTenantAsync("b");

        await using var scopeA = fixture.NewScope();
        var loginA = await scopeA.Auth.LoginAsync(a.Email, TestData.Password);

        await using var scopeB = fixture.NewScope();
        var loginB = await scopeB.Auth.LoginAsync(b.Email, TestData.Password);

        Assert.True(loginA.IsSuccess, loginA.Error.Message);
        Assert.True(loginB.IsSuccess, loginB.Error.Message);
        Assert.Equal(a.TenantId, loginA.Value.TenantId);
        Assert.Equal(b.TenantId, loginB.Value.TenantId);

        // Le jeton est valide pour l'API : signature, émetteur, audience et durée vérifiés comme le fait JwtBearer.
        var principal = new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(
            loginA.Value.AccessToken,
            new TokenValidationParameters
            {
                ValidIssuer = TenancyDatabaseFixture.Jwt.Issuer,
                ValidAudience = TenancyDatabaseFixture.Jwt.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TenancyDatabaseFixture.Jwt.Key)),
                NameClaimType = "sub",
                RoleClaimType = "role",
            },
            out _);

        Assert.Equal(a.TenantId.ToString(), principal.FindFirst("tenant_id")?.Value);
        Assert.Equal(loginA.Value.UserId.ToString(), principal.FindFirst("sub")?.Value);
        Assert.Equal(a.Email, principal.FindFirst("email")?.Value);
        Assert.True(principal.IsInRole(nameof(TenantRole.Owner)));
    }

    [Fact]
    public async Task Login_accepte_un_e_mail_en_majuscules()
    {
        var a = await fixture.SeedTenantAsync("casse");

        await using var scope = fixture.NewScope();
        var result = await scope.Auth.LoginAsync("  " + a.Email.ToUpperInvariant() + " ", TestData.Password);

        Assert.True(result.IsSuccess, result.Error.Message);
        Assert.Equal(a.TenantId, result.Value.TenantId);
    }

    [Fact]
    public async Task Login_refuse_un_mauvais_mot_de_passe_et_un_inconnu_avec_la_meme_erreur()
    {
        var a = await fixture.SeedTenantAsync("refus");

        await using var wrongPassword = fixture.NewScope();
        var bad = await wrongPassword.Auth.LoginAsync(a.Email, "Mauvais-mot-de-passe-1");

        await using var unknown = fixture.NewScope();
        var none = await unknown.Auth.LoginAsync("personne@test.local", TestData.Password);

        Assert.True(bad.IsFailure);
        Assert.True(none.IsFailure);
        Assert.Equal("auth.invalid_credentials", bad.Error.Code);
        Assert.Equal(bad.Error, none.Error);
    }

    [Fact]
    public async Task Login_refuse_un_utilisateur_desactive()
    {
        var a = await fixture.SeedTenantAsync("inactif");
        await fixture.ScalarAsync<long>(
            "WITH u AS (UPDATE tenancy.tenant_users SET is_active = false WHERE email = @e RETURNING 1) SELECT count(*) FROM u",
            ("e", a.Email));

        await using var scope = fixture.NewScope();
        var result = await scope.Auth.LoginAsync(a.Email, TestData.Password);

        Assert.True(result.IsFailure);
        Assert.Equal("auth.invalid_credentials", result.Error.Code);
    }

    [Fact]
    public async Task Login_refuse_un_tenant_desactive()
    {
        var a = await fixture.SeedTenantAsync("tenant-off");
        await fixture.ScalarAsync<long>(
            "WITH t AS (UPDATE tenancy.tenants SET is_active = false WHERE id = @id RETURNING 1) SELECT count(*) FROM t",
            ("id", a.TenantId));

        await using var scope = fixture.NewScope();
        var result = await scope.Auth.LoginAsync(a.Email, TestData.Password);

        Assert.True(result.IsFailure);
        Assert.Equal("auth.tenant_inactive", result.Error.Code);
    }

    [Fact]
    public async Task Le_refresh_token_est_stocke_hache_jamais_en_clair()
    {
        var a = await fixture.SeedTenantAsync("hash");

        await using var scope = fixture.NewScope();
        var login = await scope.Auth.LoginAsync(a.Email, TestData.Password);
        var raw = login.Value.RefreshToken;
        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();

        var clear = await fixture.ScalarAsync<long>("SELECT count(*) FROM tenancy.refresh_tokens WHERE token_hash = @t", ("t", raw));
        var hashed = await fixture.ScalarAsync<long>("SELECT count(*) FROM tenancy.refresh_tokens WHERE token_hash = @t", ("t", expectedHash));

        Assert.Equal(0, clear);
        Assert.Equal(1, hashed);
    }

    [Fact]
    public async Task Refresh_fait_tourner_le_jeton_et_la_reutilisation_ferme_toutes_les_sessions()
    {
        var a = await fixture.SeedTenantAsync("rotation");

        await using var login = fixture.NewScope();
        var first = (await login.Auth.LoginAsync(a.Email, TestData.Password)).Value;

        await using var rotate = fixture.NewScope();
        var second = await rotate.Auth.RefreshAsync(first.RefreshToken);
        Assert.True(second.IsSuccess, second.Error.Message);
        Assert.NotEqual(first.RefreshToken, second.Value.RefreshToken);
        Assert.Equal(a.TenantId, second.Value.TenantId);

        // Rejouer l'ancien jeton : refusé, et la session issue de la rotation est coupée aussi.
        await using var replay = fixture.NewScope();
        var reused = await replay.Auth.RefreshAsync(first.RefreshToken);
        Assert.True(reused.IsFailure);

        await using var afterReplay = fixture.NewScope();
        var stolenChain = await afterReplay.Auth.RefreshAsync(second.Value.RefreshToken);
        Assert.True(stolenChain.IsFailure);
    }

    [Fact]
    public async Task Refresh_refuse_un_jeton_expire_ou_inconnu()
    {
        var a = await fixture.SeedTenantAsync("expire");

        await using var login = fixture.NewScope();
        var first = (await login.Auth.LoginAsync(a.Email, TestData.Password)).Value;

        await using var later = fixture.NewScope(time: new FixedTimeProvider(DateTime.UtcNow.AddDays(30)));
        var expired = await later.Auth.RefreshAsync(first.RefreshToken);

        await using var unknown = fixture.NewScope();
        var none = await unknown.Auth.RefreshAsync("jeton-inexistant");

        Assert.True(expired.IsFailure);
        Assert.True(none.IsFailure);
    }

    [Fact]
    public async Task Mot_de_passe_oublie_ne_renvoie_aucun_jeton_et_le_reset_change_le_mot_de_passe()
    {
        var a = await fixture.SeedTenantAsync("reset");
        var notifier = new CapturingNotifier();
        const string newPassword = "Nouveau-mot-de-passe-77";

        await using var forgot = fixture.NewScope(notifier);
        var forgotResult = await forgot.Auth.ForgotPasswordAsync(a.Email);
        Assert.True(forgotResult.IsSuccess);

        var sent = Assert.Single(notifier.Sent);
        Assert.Equal(a.Email, sent.Email);

        // Une session ouverte avant le reset doit être coupée.
        await using var login = fixture.NewScope();
        var session = (await login.Auth.LoginAsync(a.Email, TestData.Password)).Value;

        await using var reset = fixture.NewScope();
        var resetResult = await reset.Auth.ResetPasswordAsync(sent.Token, newPassword);
        Assert.True(resetResult.IsSuccess, resetResult.Error.Message);

        await using var oldPassword = fixture.NewScope();
        Assert.True((await oldPassword.Auth.LoginAsync(a.Email, TestData.Password)).IsFailure);

        await using var freshPassword = fixture.NewScope();
        Assert.True((await freshPassword.Auth.LoginAsync(a.Email, newPassword)).IsSuccess);

        await using var oldSession = fixture.NewScope();
        Assert.True((await oldSession.Auth.RefreshAsync(session.RefreshToken)).IsFailure);

        // Le jeton ne sert qu'une fois.
        await using var again = fixture.NewScope();
        var second = await again.Auth.ResetPasswordAsync(sent.Token, "Encore-un-autre-mot-de-passe-9");
        Assert.True(second.IsFailure);
        Assert.Equal("auth.invalid_reset_token", second.Error.Code);
    }

    [Fact]
    public async Task Mot_de_passe_oublie_reussit_sans_rien_envoyer_pour_un_e_mail_inconnu()
    {
        var notifier = new CapturingNotifier();

        await using var scope = fixture.NewScope(notifier);
        var result = await scope.Auth.ForgotPasswordAsync("inconnu@test.local");

        Assert.True(result.IsSuccess);
        Assert.Empty(notifier.Sent);
    }

    [Fact]
    public async Task Reset_refuse_un_mot_de_passe_trop_court_et_un_jeton_invalide()
    {
        await using var scope = fixture.NewScope();

        var weak = await scope.Auth.ResetPasswordAsync("jeton", "court");
        Assert.Equal("auth.weak_password", weak.Error.Code);

        await using var invalid = fixture.NewScope();
        var bad = await invalid.Auth.ResetPasswordAsync("jeton-invalide", "Un-mot-de-passe-valide-1");
        Assert.Equal("auth.invalid_reset_token", bad.Error.Code);
    }

    [Fact]
    public async Task Le_remplissage_est_idempotent()
    {
        var a = await fixture.SeedTenantAsync("seed");

        var again = await Agent24.Tenancy.Infrastructure.Persistence.TenancySeeder.SeedAsync(
            fixture.AppConnectionString, "Autre nom", a.Email, TestData.Password);

        Assert.False(again.Created);
        Assert.Equal(a.TenantId, again.TenantId);
    }

    [Fact]
    public async Task Le_role_applicatif_ne_lit_aucun_utilisateur_sans_tenant_ni_ceux_d_un_autre_tenant()
    {
        var a = await fixture.SeedTenantAsync("iso-a");
        var b = await fixture.SeedTenantAsync("iso-b");

        // Sans tenant, même en contournant le filtre EF : la RLS ne montre rien (échec fermé).
        await using var anonymous = fixture.NewScope();
        Assert.Equal(0, await anonymous.Db.TenantUsers.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await anonymous.Db.UserCredentials.IgnoreQueryFilters().CountAsync());

        // Avec le tenant A, le tenant B reste invisible (filtre EF contourné : c'est la RLS qui protège).
        await using var asA = fixture.NewScope();
        asA.Tenant.SetTenant(a.TenantId);
        Assert.Equal(0, await asA.Db.TenantUsers.IgnoreQueryFilters().CountAsync(u => u.Email == b.Email));
        Assert.Equal(1, await asA.Db.TenantUsers.IgnoreQueryFilters().CountAsync(u => u.Email == a.Email));
    }
}
