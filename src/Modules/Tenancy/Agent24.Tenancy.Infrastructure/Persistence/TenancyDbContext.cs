using Agent24.Application.Abstractions.Tenancy;
using Agent24.Infrastructure.Core.Integration;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Tenancy.Infrastructure.Persistence;

/// <summary>DbContext du module Tenancy (schéma « tenancy »). Héritage de <see cref="ModuleDbContext"/> pour
/// l'isolation par tenant (RLS + filtre EF) et l'outbox transactionnelle.
/// Les tables sont créées par <see cref="TenancySchema"/> : les noms de colonnes ci-dessous doivent y rester identiques.</summary>
public sealed class TenancyDbContext(
    DbContextOptions<TenancyDbContext> options,
    ITenantContext tenantContext,
    MessageContext messageContext)
    : ModuleDbContext(options, tenantContext, messageContext)
{
    /// <summary>Schéma PostgreSQL du module.</summary>
    public override string Schema => TenancySchema.Schema;

    public DbSet<Domain.Tenant> Tenants { get; set; }
    public DbSet<Domain.TenantUser> TenantUsers { get; set; }
    public DbSet<UserCredential> UserCredentials { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }

    protected override void ConfigureModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Domain.Tenant>(b =>
        {
            b.ToTable("tenants");
            b.HasKey(t => t.Id);
            b.Property(t => t.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(t => t.Name).HasColumnName("name").IsRequired().HasMaxLength(200);
            b.Property(t => t.TradeName).HasColumnName("trade_name").HasMaxLength(200);
            b.Property(t => t.Email).HasColumnName("email").HasMaxLength(200);
            b.Property(t => t.IsActive).HasColumnName("is_active").IsRequired();
            b.Property(t => t.CreatedAt).HasColumnName("created_at").IsRequired();
        });

        modelBuilder.Entity<Domain.TenantUser>(b =>
        {
            b.ToTable("tenant_users");
            b.HasKey(u => u.Id);
            b.Property(u => u.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(u => u.Email).HasColumnName("email").IsRequired().HasMaxLength(200);
            b.Property(u => u.Role).HasColumnName("role").IsRequired();
            b.Property(u => u.IsActive).HasColumnName("is_active").IsRequired();
            b.Property(u => u.CreatedAt).HasColumnName("created_at").IsRequired();
            // E-mail unique sur toute la plateforme : il sert à retrouver le tenant au login (D-028).
            b.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<UserCredential>(b =>
        {
            b.ToTable("user_credentials");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(c => c.TenantUserId).HasColumnName("tenant_user_id").IsRequired();
            b.Property(c => c.PasswordHash).HasColumnName("password_hash").IsRequired().HasMaxLength(500);
            b.Property(c => c.CreatedAt).HasColumnName("created_at").IsRequired();
            b.Property(c => c.UpdatedAt).HasColumnName("updated_at");
            b.HasIndex(c => c.TenantUserId).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("refresh_tokens");
            b.HasKey(t => t.Id);
            b.Property(t => t.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(t => t.TenantUserId).HasColumnName("tenant_user_id").IsRequired();
            b.Property(t => t.TokenHash).HasColumnName("token_hash").IsRequired().HasMaxLength(64);
            b.Property(t => t.ExpiresAt).HasColumnName("expires_at").IsRequired();
            b.Property(t => t.RevokedAt).HasColumnName("revoked_at");
            b.Property(t => t.ReplacedByTokenHash).HasColumnName("replaced_by_token_hash").HasMaxLength(64);
            b.HasIndex(t => t.TokenHash).IsUnique();
            b.HasIndex(t => new { t.TenantUserId, t.RevokedAt });
        });

        modelBuilder.Entity<PasswordResetToken>(b =>
        {
            b.ToTable("password_reset_tokens");
            b.HasKey(t => t.Id);
            b.Property(t => t.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(t => t.TenantUserId).HasColumnName("tenant_user_id").IsRequired();
            b.Property(t => t.TokenHash).HasColumnName("token_hash").IsRequired().HasMaxLength(64);
            b.Property(t => t.ExpiresAt).HasColumnName("expires_at").IsRequired();
            b.Property(t => t.UsedAt).HasColumnName("used_at");
            b.HasIndex(t => t.TokenHash).IsUnique();
            b.HasIndex(t => new { t.TenantUserId, t.UsedAt });
        });
    }
}
