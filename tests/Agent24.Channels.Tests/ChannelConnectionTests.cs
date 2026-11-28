using Agent24.Channels.Domain;

namespace Agent24.Channels.Tests;

/// <summary>M1.1.1 : règles de l'agrégat <see cref="ChannelConnection"/> (sans base de données).</summary>
public class ChannelConnectionTests
{
    private static readonly DateTime T0 = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime T1 = T0.AddMinutes(5);
    private static readonly DateTime T2 = T0.AddMinutes(10);

    private static ChannelConnection NewConnection(string name = "WhatsApp boutique") =>
        ChannelConnection.Create(Guid.NewGuid(), ChannelType.WhatsAppWuzapi, name, "v1:k1:secrets", "v1:k1:webhook", T0);

    [Fact]
    public void Une_connexion_creee_est_active_et_non_couplee()
    {
        var connection = NewConnection("  WhatsApp boutique  ");

        Assert.Equal("WhatsApp boutique", connection.Name);
        Assert.Equal(ChannelType.WhatsAppWuzapi, connection.Type);
        Assert.Equal(ChannelSessionState.Pending, connection.SessionState);
        Assert.Equal(T0, connection.SessionStateChangedAt);
        Assert.True(connection.IsActive);
        Assert.Null(connection.ExternalId);
        Assert.Equal(T0, connection.CreatedAt);
        Assert.Null(connection.UpdatedAt);
        Assert.Equal(Guid.Empty, connection.TenantId);
    }

    [Fact]
    public void Le_tenant_se_verrouille_apres_son_attribution()
    {
        var connection = NewConnection();
        var tenant = Guid.NewGuid();

        connection.AssignTenant(tenant);

        Assert.Equal(tenant, connection.TenantId);
        Assert.Throws<InvalidOperationException>(() => connection.AssignTenant(Guid.NewGuid()));
    }

    [Fact]
    public void Les_arguments_invalides_sont_refuses()
    {
        var id = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => ChannelConnection.Create(Guid.Empty, ChannelType.Email, "x", "s", "w", T0));
        Assert.Throws<ArgumentException>(() => ChannelConnection.Create(id, (ChannelType)99, "x", "s", "w", T0));
        Assert.Throws<ArgumentException>(() => ChannelConnection.Create(id, ChannelType.Email, "  ", "s", "w", T0));
        Assert.Throws<ArgumentException>(() => ChannelConnection.Create(id, ChannelType.Email, new string('n', 201), "s", "w", T0));
        Assert.Throws<ArgumentException>(() => ChannelConnection.Create(id, ChannelType.Email, "x", "", "w", T0));
        Assert.Throws<ArgumentException>(() => ChannelConnection.Create(id, ChannelType.Email, "x", "s", " ", T0));
        Assert.Throws<ArgumentException>(() =>
            ChannelConnection.Create(id, ChannelType.Email, "x", "s", "w", new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Local)));
        Assert.Throws<ArgumentException>(() =>
            ChannelConnection.Create(id, ChannelType.Email, "x", "s", "w", new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void Le_couplage_renseigne_l_identifiant_externe_et_l_etat()
    {
        var connection = NewConnection();

        connection.MarkConnected("  22997000000  ", T1);

        Assert.Equal(ChannelSessionState.Connected, connection.SessionState);
        Assert.Equal("22997000000", connection.ExternalId);
        Assert.Equal(T1, connection.SessionStateChangedAt);
        Assert.Equal(T1, connection.UpdatedAt);
    }

    [Fact]
    public void Un_couplage_repete_ne_change_rien()
    {
        var connection = NewConnection();
        connection.MarkConnected("22997000000", T1);

        connection.MarkConnected("22997000000", T2);

        Assert.Equal(T1, connection.SessionStateChangedAt);
        Assert.Equal(T1, connection.UpdatedAt);
    }

    [Fact]
    public void Un_couplage_sans_identifiant_conserve_celui_deja_connu()
    {
        var connection = NewConnection();
        connection.MarkConnected("22997000000", T1);
        connection.MarkDisconnected(T1.AddMinutes(1));

        connection.MarkConnected(null, T2);

        Assert.Equal("22997000000", connection.ExternalId);
        Assert.Equal(ChannelSessionState.Connected, connection.SessionState);
    }

    [Fact]
    public void Un_identifiant_externe_trop_long_est_refuse()
    {
        var connection = NewConnection();

        Assert.Throws<ArgumentException>(() => connection.MarkConnected(new string('9', 201), T1));
        Assert.Equal(ChannelSessionState.Pending, connection.SessionState);
    }

    [Fact]
    public void La_deconnexion_change_l_etat_une_seule_fois()
    {
        var connection = NewConnection();
        connection.MarkConnected("22997000000", T0.AddMinutes(1));

        connection.MarkDisconnected(T1);
        connection.MarkDisconnected(T2);

        Assert.Equal(ChannelSessionState.Disconnected, connection.SessionState);
        Assert.Equal(T1, connection.SessionStateChangedAt);
    }

    [Fact]
    public void Le_remplacement_des_secrets_met_a_jour_la_date()
    {
        var connection = NewConnection();

        connection.ReplaceSecrets("v1:k2:nouveaux", T1);
        connection.ReplaceWebhookSecret("v1:k2:webhook", T2);

        Assert.Equal("v1:k2:nouveaux", connection.EncryptedSecrets);
        Assert.Equal("v1:k2:webhook", connection.EncryptedWebhookSecret);
        Assert.Equal(T2, connection.UpdatedAt);
        Assert.Throws<ArgumentException>(() => connection.ReplaceSecrets(" ", T2));
        Assert.Throws<ArgumentException>(() => connection.ReplaceWebhookSecret("", T2));
    }

    [Fact]
    public void Renommer_valide_le_nom()
    {
        var connection = NewConnection();

        connection.Rename("  Support  ", T1);

        Assert.Equal("Support", connection.Name);
        Assert.Equal(T1, connection.UpdatedAt);
        Assert.Throws<ArgumentException>(() => connection.Rename("", T2));
    }

    [Fact]
    public void Desactiver_puis_reactiver_est_idempotent()
    {
        var connection = NewConnection();

        connection.Deactivate(T1);
        connection.Deactivate(T2);
        Assert.False(connection.IsActive);
        Assert.Equal(T1, connection.UpdatedAt);

        connection.Activate(T2);
        Assert.True(connection.IsActive);
        Assert.Equal(T2, connection.UpdatedAt);
    }
}
