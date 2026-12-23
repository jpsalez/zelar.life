using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;

namespace Zelar.Api.Data;

public class ZelarDbContext(DbContextOptions<ZelarDbContext> options) : DbContext(options)
{
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<AuditEntry>(audit =>
        {
            audit.Property(entry => entry.Via).HasConversion<string>();
            audit.Property(entry => entry.Before).HasColumnType("jsonb");
            audit.Property(entry => entry.After).HasColumnType("jsonb");
            audit.HasIndex(entry => new { entry.PatientId, entry.At });
        });
}
