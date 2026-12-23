using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Data;

public class ZelarDbContext(DbContextOptions<ZelarDbContext> options) : DbContext(options)
{
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<CoverageWindow> CoverageWindows => Set<CoverageWindow>();
    public DbSet<Consent> Consents => Set<Consent>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Invitation> Invitations => Set<Invitation>();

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
        modelBuilder.Entity<Patient>(patient =>
        {
            patient.Property(entity => entity.FullName).HasMaxLength(120);
            patient.Property(entity => entity.Nickname).HasMaxLength(60);
            patient.Property(entity => entity.Version).IsRowVersion();
            patient.HasIndex(entity => entity.DeleteAt).HasFilter("\"DeleteAt\" IS NOT NULL");
        });
        modelBuilder.Entity<CoverageWindow>()
            .HasOne<Patient>().WithMany().HasForeignKey(window => window.PatientId);
        modelBuilder.Entity<Consent>(consent =>
        {
            consent.Property(entity => entity.GivenAs).HasConversion<string>();
            consent.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            consent.HasIndex(entity => entity.PatientId).IsUnique()
                .HasFilter("\"RevokedAt\" IS NULL AND \"SupersededAt\" IS NULL");
        });
        modelBuilder.Entity<Membership>(membership =>
        {
            membership.PrimitiveCollection(entity => entity.Roles).ElementType().HasConversion<string>();
            membership.Property(entity => entity.Relation).HasMaxLength(30);
            membership.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            membership.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            membership.HasIndex(entity => new { entity.UserId, entity.PatientId }).IsUnique();
        });
        modelBuilder.Entity<Invitation>(invitation =>
        {
            invitation.PrimitiveCollection(entity => entity.Roles).ElementType().HasConversion<string>();
            invitation.Property(entity => entity.Name).HasMaxLength(120);
            invitation.Property(entity => entity.Relation).HasMaxLength(30);
            invitation.Property(entity => entity.Contact).HasMaxLength(254);
            invitation.Property(entity => entity.DeclineNote).HasMaxLength(500);
            invitation.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            invitation.HasOne<User>().WithMany().HasForeignKey(entity => entity.CreatedByUserId);
            invitation.HasIndex(entity => entity.CodeHash).IsUnique();
            invitation.HasIndex(entity => new { entity.PatientId, entity.Contact }).IsUnique()
                .HasFilter("\"AcceptedAt\" IS NULL AND \"CanceledAt\" IS NULL AND \"DeclinedAt\" IS NULL");
        });
        modelBuilder.Entity<AuditEntry>(audit =>
        {
            audit.HasOne<Patient>().WithMany().HasForeignKey(entry => entry.PatientId);
            audit.Property(entry => entry.Via).HasConversion<string>();
            audit.Property(entry => entry.Before).HasColumnType("jsonb");
            audit.Property(entry => entry.After).HasColumnType("jsonb");
            audit.HasIndex(entry => new { entry.PatientId, entry.At });
        });
    }
}
