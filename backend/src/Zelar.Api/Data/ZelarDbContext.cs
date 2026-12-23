using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Auth;

namespace Zelar.Api.Data;

public class ZelarDbContext(DbContextOptions<ZelarDbContext> options) : DbContext(options)
{
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.Property(entity => entity.Name).HasMaxLength(120);
            user.Property(entity => entity.Email).HasMaxLength(254);
            user.Property(entity => entity.Phone).HasMaxLength(11);
            user.HasIndex(entity => entity.Email).IsUnique();
        });
        modelBuilder.Entity<RefreshToken>(refresh =>
        {
            refresh.HasOne<User>().WithMany().HasForeignKey(token => token.UserId);
            refresh.HasIndex(token => token.TokenHash).IsUnique();
        });
        modelBuilder.Entity<PasswordReset>(reset =>
        {
            reset.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            reset.HasIndex(entity => entity.TokenHash).IsUnique();
        });
        modelBuilder.Entity<AuditEntry>(audit =>
        {
            audit.Property(entry => entry.Via).HasConversion<string>();
            audit.Property(entry => entry.Before).HasColumnType("jsonb");
            audit.Property(entry => entry.After).HasColumnType("jsonb");
            audit.HasIndex(entry => new { entry.PatientId, entry.At });
        });
    }
}
