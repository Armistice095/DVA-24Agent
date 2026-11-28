using Agent24.Application.Abstractions.Tenancy;
using Agent24.Channels.Domain;
using Agent24.Infrastructure.Core.Integration;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Channels.Infrastructure.Persistence;

/// <summary>DbContext du module Channels (schéma « channels »). Héritage de <see cref="ModuleDbContext"/> pour
/// l'isolation par tenant (RLS + filtre EF) et l'outbox transactionnelle.
/// Les tables sont créées par <see cref="ChannelsSchema"/> : les noms de colonnes ci-dessous doivent y rester identiques.</summary>
public sealed class ChannelsDbContext(
    DbContextOptions<ChannelsDbContext> options,
    ITenantContext tenantContext,
    MessageContext messageContext)
    : ModuleDbContext(options, tenantContext, messageContext)
{
    /// <summary>Schéma PostgreSQL du module.</summary>
    public override string Schema => ChannelsSchema.Schema;

    public DbSet<ChannelConnection> ChannelConnections { get; set; }

    protected override void ConfigureModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChannelConnection>(b =>
        {
            b.ToTable("channel_connections");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(c => c.Type).HasColumnName("type").IsRequired();
            b.Property(c => c.Name).HasColumnName("name").IsRequired().HasMaxLength(ChannelConnection.NameMaxLength);
            b.Property(c => c.ExternalId).HasColumnName("external_id").HasMaxLength(ChannelConnection.ExternalIdMaxLength);
            b.Property(c => c.SessionState).HasColumnName("session_state").IsRequired();
            b.Property(c => c.SessionStateChangedAt).HasColumnName("session_state_changed_at").IsRequired();
            b.Property(c => c.EncryptedSecrets).HasColumnName("encrypted_secrets").IsRequired();
            b.Property(c => c.EncryptedWebhookSecret).HasColumnName("encrypted_webhook_secret").IsRequired();
            b.Property(c => c.IsActive).HasColumnName("is_active").IsRequired();
            b.Property(c => c.CreatedAt).HasColumnName("created_at").IsRequired();
            b.Property(c => c.UpdatedAt).HasColumnName("updated_at");

            // Un même identifiant externe (numéro WhatsApp…) ne peut être connecté qu'une fois par tenant et par type de canal.
            b.HasIndex(c => new { c.TenantId, c.Type, c.ExternalId })
                .IsUnique()
                .HasFilter("external_id IS NOT NULL");
        });
    }
}
