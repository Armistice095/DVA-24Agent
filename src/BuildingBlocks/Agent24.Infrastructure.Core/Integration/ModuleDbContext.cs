using System.Diagnostics;
using System.Text.Json;
using Agent24.Application.Abstractions.Integration;
using Agent24.Application.Abstractions.Tenancy;
using Agent24.Infrastructure.Core.Integration.Outbox;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Infrastructure.Core.Integration;

/// <summary>
/// Base du DbContext d'un module : isolation par tenant (héritée) et outbox transactionnelle.
/// Les tables outbox et inbox du schéma sont créées par <see cref="MessagingSchema.Script"/>, à appeler
/// depuis la première migration du module.
/// </summary>
public abstract class ModuleDbContext(
    DbContextOptions options,
    ITenantContext tenantContext,
    MessageContext messageContext)
    : TenantDbContext(options, tenantContext), IOutbox
{
    /// <summary>Schéma PostgreSQL du module.</summary>
    public abstract string Schema { get; }

    public void Publish(IIntegrationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var messageType = message.GetType();

        Set<OutboxMessage>().Add(new OutboxMessage(
            message.MessageId,
            MessageContract.NameOf(messageType),
            JsonSerializer.Serialize(message, messageType, MessageContract.SerializerOptions),
            message.OccurredOn.ToUniversalTime(),
            messageContext.GetOrCreateCorrelationId(),
            Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity ? activity.Id : null));
    }

    /// <summary>Configuration des tables propres au module.</summary>
    protected abstract void ConfigureModule(ModelBuilder modelBuilder);

    protected sealed override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        ConfigureModule(modelBuilder);

        modelBuilder.Entity<OutboxMessage>(b =>
        {
            // Table gérée par MessagingSchema.Script (RLS, droits, colonnes du relais) : hors migrations EF.
            b.ToTable("outbox_messages", Schema, t => t.ExcludeFromMigrations());
            b.HasKey(m => m.Id);
            b.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(m => m.Type).HasColumnName("type").IsRequired();
            b.Property(m => m.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
            b.Property(m => m.OccurredOn).HasColumnName("occurred_on");
            b.Property(m => m.CorrelationId).HasColumnName("correlation_id").IsRequired();
            b.Property(m => m.TraceParent).HasColumnName("trace_parent");
        });
    }
}
