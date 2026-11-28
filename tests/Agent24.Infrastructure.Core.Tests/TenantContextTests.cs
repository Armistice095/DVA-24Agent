using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Tenancy;

namespace Agent24.Infrastructure.Core.Tests;

public class TenantContextTests
{
    [Fact]
    public void Aucun_tenant_par_defaut()
    {
        var context = new TenantContext();

        Assert.Null(context.TenantId);
    }

    [Fact]
    public void Le_tenant_se_fixe_une_fois()
    {
        var id = Guid.NewGuid();
        var context = new TenantContext();

        context.SetTenant(id);
        context.SetTenant(id);

        Assert.Equal(id, context.TenantId);
    }

    [Fact]
    public void Changer_de_tenant_dans_la_meme_portee_est_refuse()
    {
        var context = new TenantContext();
        context.SetTenant(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => context.SetTenant(Guid.NewGuid()));
    }

    [Fact]
    public void Un_tenant_vide_est_refuse()
    {
        Assert.Throws<ArgumentException>(() => new TenantContext().SetTenant(Guid.Empty));
    }
}

public class TenantRowLevelSecurityTests
{
    [Fact]
    public void Le_script_active_et_force_la_RLS_et_cree_la_politique()
    {
        var sql = TenantRowLevelSecurity.Script("orders", "orders");

        Assert.Contains("ENABLE ROW LEVEL SECURITY", sql);
        Assert.Contains("FORCE ROW LEVEL SECURITY", sql);
        Assert.Contains("CREATE POLICY tenant_isolation", sql);
        Assert.Contains("WITH CHECK", sql);
        Assert.Contains("\"orders\".\"orders\"", sql);
    }

    [Theory]
    [InlineData("orders; DROP TABLE x")]
    [InlineData("Orders")]
    [InlineData("a b")]
    [InlineData("")]
    public void Un_identifiant_dangereux_est_refuse(string identifier)
    {
        Assert.Throws<ArgumentException>(() => TenantRowLevelSecurity.Script(identifier, "t"));
    }
}
