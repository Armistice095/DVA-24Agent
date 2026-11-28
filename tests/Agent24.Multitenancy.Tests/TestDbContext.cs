using Agent24.Application.Abstractions.Tenancy;
using Agent24.Infrastructure.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Multitenancy.Tests;

public sealed class TestDbContext(DbContextOptions<TestDbContext> options, ITenantContext tenantContext)
    : TenantDbContext(options, tenantContext)
{
    public DbSet<Widget> Widgets => Set<Widget>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("test");

        modelBuilder.Entity<Widget>(b =>
        {
            b.ToTable("widgets");
            b.HasKey(w => w.Id);
            b.Property(w => w.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(w => w.Name).HasColumnName("name").IsRequired();
        });
    }
}
