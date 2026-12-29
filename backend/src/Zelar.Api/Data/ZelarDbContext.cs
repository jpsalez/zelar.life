using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelar.Api.Common;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Data;

public partial class ZelarDbContext(DbContextOptions<ZelarDbContext> options) : DbContext(options)
{
    /// <summary>O caminho que a auditoria desta requisição registra: as telas ou o assistente.</summary>
    public AuditVia Via { get; set; }

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
    public DbSet<SignInFailure> SignInFailures => Set<SignInFailure>();
    public DbSet<TwoFactor> TwoFactors => Set<TwoFactor>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<PatientCheck> PatientChecks => Set<PatientCheck>();
    public DbSet<CoverageWindow> CoverageWindows => Set<CoverageWindow>();
    public DbSet<Consent> Consents => Set<Consent>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<PlanItem> PlanItems => Set<PlanItem>();
    public DbSet<PlanItemVersion> PlanItemVersions => Set<PlanItemVersion>();
    public DbSet<CareNote> CareNotes => Set<CareNote>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<CareRecord> CareRecords => Set<CareRecord>();
    public DbSet<RecordEdit> RecordEdits => Set<RecordEdit>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<ShiftSeries> ShiftSeries => Set<ShiftSeries>();
    public DbSet<ShiftRequest> ShiftRequests => Set<ShiftRequest>();

    public DbSet<PlanChangeSeen> PlanChangesSeen => Set<PlanChangeSeen>();
    public DbSet<Handoff> Handoffs => Set<Handoff>();
    public DbSet<HandoffAck> HandoffAcks => Set<HandoffAck>();
    public DbSet<HandoffAudio> HandoffAudios => Set<HandoffAudio>();
    public DbSet<HandoffNote> HandoffNotes => Set<HandoffNote>();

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
        modelBuilder.Entity<SignInFailure>().HasKey(failure => failure.EmailHash);
        modelBuilder.Entity<TwoFactor>(twoFactor =>
        {
            twoFactor.HasKey(entity => entity.UserId);
            twoFactor.HasOne<User>().WithOne().HasForeignKey<TwoFactor>(entity => entity.UserId);
            twoFactor.HasIndex(entity => entity.ChallengeHash).IsUnique();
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
        modelBuilder.Entity<PatientCheck>(check =>
        {
            check.HasKey(entity => entity.PatientId);
            check.HasOne<Patient>().WithOne().HasForeignKey<PatientCheck>(entity => entity.PatientId);
            check.HasIndex(entity => entity.DueAt);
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
        modelBuilder.Entity<PlanItem>(item =>
        {
            item.Property(entity => entity.Kind).HasConversion<string>();
            item.Property(entity => entity.Version).IsRowVersion();
            item.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            item.HasIndex(entity => entity.PatientId);
        });
        modelBuilder.Entity<PlanItemVersion>(version =>
        {
            version.Property(entity => entity.Action).HasConversion<string>();
            version.Property(entity => entity.Status).HasConversion<string>();
            version.Property(entity => entity.Data).HasColumnType("jsonb");
            version.HasOne<PlanItem>().WithMany(item => item.Versions).HasForeignKey(entity => entity.PlanItemId);
            version.HasIndex(entity => new { entity.PlanItemId, entity.EffectiveFrom });
        });
        modelBuilder.Entity<CareNote>(note =>
        {
            note.Property(entity => entity.Kind).HasConversion<string>();
            note.Property(entity => entity.Version).IsRowVersion();
            note.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            note.HasIndex(entity => entity.PatientId);
        });
        modelBuilder.Entity<Contact>(contact =>
        {
            contact.Property(entity => entity.Kind).HasConversion<string>();
            contact.Property(entity => entity.Name).HasMaxLength(120);
            contact.Property(entity => entity.Phone).HasMaxLength(30);
            contact.Property(entity => entity.Note).HasMaxLength(200);
            contact.Property(entity => entity.Version).IsRowVersion();
            contact.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            contact.HasIndex(entity => entity.PatientId);
        });
        modelBuilder.Entity<CareRecord>(record =>
        {
            record.Property(entity => entity.Id).ValueGeneratedNever();
            record.Property(entity => entity.Type).HasConversion<string>();
            record.Property(entity => entity.Status).HasConversion<string>();
            record.Property(entity => entity.Via).HasConversion<string>();
            record.PrimitiveCollection(entity => entity.Flags).ElementType().HasConversion<string>();
            record.Property(entity => entity.Data).HasColumnType("jsonb");
            record.Property(entity => entity.Version).IsRowVersion();
            record.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            // O item só tem exclusão lógica; NO ACTION confere no fim do comando e deixa o expurgo apagar os dois.
            record.HasOne<PlanItem>().WithMany().HasForeignKey(entity => entity.PlanItemId)
                .OnDelete(DeleteBehavior.NoAction);
            // Uma dose tem um só registro ativo, inclusive em corrida.
            record.HasIndex(entity => new
            {
                entity.PatientId,
                entity.PlanItemId,
                entity.ScheduledDate,
                entity.ScheduledTime,
            }).IsUnique().HasFilter("\"ScheduledTime\" IS NOT NULL AND \"DeletedAt\" IS NULL AND NOT \"IsDuplicate\"");
            record.HasIndex(entity => new { entity.PatientId, entity.At });
            record.HasIndex(entity => new { entity.PatientId, entity.UpdatedAt });
            record.HasIndex(entity => new { entity.PatientId, entity.ScheduledDate });
            record.HasIndex(entity => new { entity.PatientId, entity.PlanItemId, entity.At });
        });
        modelBuilder.Entity<RecordEdit>(edit =>
        {
            edit.HasOne<CareRecord>().WithMany(record => record.Edits).HasForeignKey(entity => entity.RecordId);
            edit.Property(entity => entity.Before).HasColumnType("jsonb");
            edit.HasIndex(entity => new { entity.RecordId, entity.At });
        });
        modelBuilder.Entity<Photo>(photo =>
        {
            photo.Property(entity => entity.Id).ValueGeneratedNever();
            photo.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            photo.HasOne<CareRecord>().WithMany().HasForeignKey(entity => entity.RecordId);
            photo.HasIndex(entity => entity.RecordId);
        });
        modelBuilder.Entity<Account>(account =>
        {
            account.Property(entity => entity.Id).ValueGeneratedNever();
            account.Property(entity => entity.What).HasMaxLength(2000);
            account.Property(entity => entity.Involved).HasMaxLength(200);
            account.Property(entity => entity.Previous).HasColumnType("jsonb");
            account.Property(entity => entity.Version).IsRowVersion();
            account.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            account.HasOne<User>().WithMany().HasForeignKey(entity => entity.AuthorUserId);
            account.HasIndex(entity => new { entity.PatientId, entity.OccurredAt });
        });
        modelBuilder.Entity<Shift>(shift =>
        {
            shift.Property(entity => entity.Id).ValueGeneratedNever();
            shift.Property(entity => entity.Version).IsRowVersion();
            shift.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            shift.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            shift.HasIndex(entity => entity.UserId, Shift.ActiveIndex).IsUnique()
                .HasFilter("\"StartedAt\" IS NOT NULL AND \"EndedAt\" IS NULL");
            shift.HasIndex(entity => new { entity.PatientId, entity.PlannedStart });
            shift.HasIndex(entity => new { entity.UserId, entity.PlannedStart });
            shift.Property(entity => entity.CancelReason).HasConversion<string>();
            // Inclusive os cancelados, para o job não recriar um dia.
            shift.HasIndex(entity => new { entity.SeriesId, entity.LocalDate }).IsUnique();
            shift.HasOne<ShiftSeries>().WithMany().HasForeignKey(entity => entity.SeriesId)
                .OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<ShiftSeries>(series =>
        {
            series.Property(entity => entity.Repeat).HasColumnType("jsonb").HasConversion(
                repeat => JsonSerializer.Serialize(repeat, ApiJson.Options),
                json => JsonSerializer.Deserialize<Repeat>(json, ApiJson.Options)!);
            series.Property(entity => entity.Version).IsRowVersion();
            series.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            series.HasOne<User>().WithMany().HasForeignKey(entity => entity.CaregiverUserId);
            series.HasIndex(entity => entity.PatientId);
        });
        modelBuilder.Entity<ShiftRequest>(request =>
        {
            request.Property(entity => entity.Id).ValueGeneratedNever();
            request.Property(entity => entity.Status).HasConversion<string>();
            request.Property(entity => entity.Version).IsRowVersion();
            request.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            request.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            request.HasOne<Shift>().WithMany().HasForeignKey(entity => entity.ShiftId)
                .OnDelete(DeleteBehavior.NoAction);
            request.HasIndex(entity => new { entity.PatientId, entity.UserId, entity.Start, entity.End }).IsUnique()
                .HasFilter("\"Status\" = 'Pending'");
        });
        modelBuilder.Entity<PlanChangeSeen>(seen =>
        {
            seen.HasKey(entity => new { entity.PlanItemVersionId, entity.UserId });
            seen.HasOne<PlanItemVersion>().WithMany().HasForeignKey(entity => entity.PlanItemVersionId);
            seen.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
        });
        modelBuilder.Entity<Handoff>(handoff =>
        {
            handoff.Property(entity => entity.Id).ValueGeneratedNever();
            handoff.Property(entity => entity.Version).IsRowVersion();
            StoreAsJsonb(handoff.Property(entity => entity.Pending));
            StoreAsJsonb(handoff.Property(entity => entity.Upcoming));
            handoff.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            handoff.HasOne<Shift>().WithMany().HasForeignKey(entity => entity.ShiftId);
            handoff.HasIndex(entity => entity.ShiftId).IsUnique();
            handoff.HasIndex(entity => new { entity.PatientId, entity.SentAt }).IsDescending(false, true);
        });
        modelBuilder.Entity<HandoffAck>(ack =>
        {
            ack.HasKey(entity => new { entity.HandoffId, entity.UserId });
            ack.HasOne<Handoff>().WithMany().HasForeignKey(entity => entity.HandoffId);
            ack.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
        });
        modelBuilder.Entity<HandoffAudio>(audio =>
        {
            audio.Property(entity => entity.Id).ValueGeneratedNever();
            audio.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            audio.HasOne<Shift>().WithMany().HasForeignKey(entity => entity.ShiftId);
            audio.HasIndex(entity => entity.ShiftId);
        });
        modelBuilder.Entity<HandoffNote>(note =>
        {
            note.Property(entity => entity.Id).ValueGeneratedNever();
            note.Property(entity => entity.Text).HasMaxLength(1000);
            // Só para o indexador da busca, que lê a versão de toda origem do mesmo jeito.
            note.Property<uint>("Version").IsRowVersion();
            note.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            note.HasOne<Shift>().WithMany().HasForeignKey(entity => entity.ShiftId);
            note.HasIndex(entity => entity.ShiftId);
        });
        ConfigureInbox(modelBuilder);
        ConfigureEmergency(modelBuilder);
        ConfigureAssistant(modelBuilder);
        ConfigureReports(modelBuilder);
        ConfigureShopping(modelBuilder);
        modelBuilder.Entity<AuditEntry>(audit =>
        {
            audit.HasOne<Patient>().WithMany().HasForeignKey(entry => entry.PatientId);
            audit.Property(entry => entry.Via).HasConversion<string>();
            audit.Property(entry => entry.Before).HasColumnType("jsonb");
            audit.Property(entry => entry.After).HasColumnType("jsonb");
            audit.HasIndex(entry => new { entry.PatientId, entry.At });
            audit.HasIndex(entry => entry.EntityId);
        });
    }

    private static void StoreAsJsonb<T>(PropertyBuilder<T[]> property) =>
        property.HasColumnType("jsonb").HasConversion(
            items => JsonSerializer.Serialize(items, ApiJson.Options),
            json => JsonSerializer.Deserialize<T[]>(json, ApiJson.Options)!,
            new ValueComparer<T[]>(
                (first, second) => first!.SequenceEqual(second!),
                items => items.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
                items => items.ToArray()));
}
