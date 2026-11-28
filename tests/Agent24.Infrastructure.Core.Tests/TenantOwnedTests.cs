using Agent24.SharedKernel;

namespace Agent24.Infrastructure.Core.Tests;

public class TenantOwnedTests
{
    private sealed class Sample(Guid id) : TenantAggregateRoot<Guid>(id);

    [Fact]
    public void Le_tenant_est_assigne_une_fois()
    {
        var tenant = Guid.NewGuid();
        var sample = new Sample(Guid.NewGuid());

        sample.AssignTenant(tenant);

        Assert.Equal(tenant, sample.TenantId);
    }

    [Fact]
    public void Reassigner_le_meme_tenant_est_tolere()
    {
        var tenant = Guid.NewGuid();
        var sample = new Sample(Guid.NewGuid());
        sample.AssignTenant(tenant);

        sample.AssignTenant(tenant);

        Assert.Equal(tenant, sample.TenantId);
    }

    [Fact]
    public void Le_tenant_est_verrouille_apres_assignation()
    {
        var sample = new Sample(Guid.NewGuid());
        sample.AssignTenant(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => sample.AssignTenant(Guid.NewGuid()));
    }

    [Fact]
    public void Un_tenant_vide_est_refuse()
    {
        var sample = new Sample(Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => sample.AssignTenant(Guid.Empty));
    }
}
