using Agent24.SharedKernel;

namespace Agent24.Multitenancy.Tests;

/// <summary>Entité de test rattachée à un tenant.</summary>
public sealed class Widget : TenantAggregateRoot<Guid>
{
    private Widget()
    {
    }

    public Widget(string name)
        : this(Guid.NewGuid(), name)
    {
    }

    public Widget(Guid id, string name)
        : base(id)
    {
        Name = name;
    }

    public string Name { get; private set; } = string.Empty;
}
