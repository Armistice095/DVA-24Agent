using System.Collections.Concurrent;
using Agent24.Application.Abstractions.Integration;
using Agent24.Application.Abstractions.Tenancy;
using Agent24.Infrastructure.Core.Integration;
using Agent24.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Messaging.Tests;

/// <summary>Module de test minimal : une table métier, un message et son consommateur.</summary>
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

[MessageName("test.widget-requested.v1")]
public sealed record WidgetRequested(string Name) : IntegrationMessage;

public sealed class TestModuleDbContext(
    DbContextOptions<TestModuleDbContext> options,
    ITenantContext tenantContext,
    MessageContext messageContext)
    : ModuleDbContext(options, tenantContext, messageContext)
{
    public override string Schema => "test";

    public DbSet<Widget> Widgets => Set<Widget>();

    protected override void ConfigureModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Widget>(b =>
        {
            b.ToTable("widgets");
            b.HasKey(w => w.Id);
            b.Property(w => w.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(w => w.Name).HasColumnName("name").IsRequired();
        });
    }
}

/// <summary>Observe les appels du handler et pilote les échecs simulés.</summary>
public sealed class HandlerProbe
{
    private readonly ConcurrentDictionary<string, int> _attempts = new();
    private readonly ConcurrentDictionary<string, int> _failures = new();

    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    /// <summary>Les <paramref name="times"/> premières tentatives pour ce nom échoueront.</summary>
    public void FailFirst(string name, int times) => _failures[name] = times;

    public int Attempts(string name) => _attempts.GetValueOrDefault(name);

    internal bool RecordAttemptAndShouldFail(string name)
    {
        var attempt = _attempts.AddOrUpdate(name, 1, (_, current) => current + 1);
        return attempt <= _failures.GetValueOrDefault(name);
    }
}

public sealed class CreateWidgetHandler(TestModuleDbContext dbContext, HandlerProbe probe)
    : IIntegrationMessageHandler<WidgetRequested>
{
    public async Task Handle(WidgetRequested message, CancellationToken cancellationToken)
    {
        var shouldFail = probe.RecordAttemptAndShouldFail(message.Name);

        dbContext.Widgets.Add(new Widget(message.Name));
        await dbContext.SaveChangesAsync(cancellationToken);
        await Task.Delay(probe.Delay, cancellationToken);

        // Après l'écriture : prouve que la transaction annule bien ce qui a déjà été enregistré.
        if (shouldFail)
        {
            throw new InvalidOperationException("Échec simulé");
        }
    }
}
