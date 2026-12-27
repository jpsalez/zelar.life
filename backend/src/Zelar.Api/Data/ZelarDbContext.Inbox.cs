using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Data;

public partial class ZelarDbContext
{
    public DbSet<InboxItem> InboxItems => Set<InboxItem>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<CareSignal> CareSignals => Set<CareSignal>();

    private static void ConfigureInbox(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InboxItem>(item =>
        {
            item.Property(entity => entity.Kind).HasConversion<string>();
            item.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            item.HasOne<User>().WithMany().HasForeignKey(entity => entity.RecipientUserId);
            item.HasIndex(entity => new { entity.RecipientUserId, entity.DedupKey }).IsUnique();
            item.HasIndex(entity => new { entity.RecipientUserId, entity.ResolvedAt, entity.CreatedAt })
                .IsDescending(false, false, true);
            item.HasIndex(entity => new { entity.SubjectType, entity.SubjectId });
            item.HasIndex(entity => entity.DedupKey);
        });
        modelBuilder.Entity<Delivery>(delivery =>
        {
            delivery.Property(entity => entity.Channel).HasConversion<string>();
            delivery.Property(entity => entity.Status).HasConversion<string>();
            delivery.Property(entity => entity.Signal).HasConversion<string>();
            delivery.HasOne<InboxItem>().WithMany().HasForeignKey(entity => entity.InboxItemId);
            delivery.HasIndex(entity => new { entity.InboxItemId, entity.Channel, entity.DeviceId, entity.Signal })
                .IsUnique().AreNullsDistinct(false);
            // A fila, que o envio consulta a cada volta.
            delivery.HasIndex(entity => entity.NextAttemptAt).HasFilter("\"Status\" = 'Queued'");
        });
        modelBuilder.Entity<Device>(device =>
        {
            device.Property(entity => entity.PushToken).HasMaxLength(2048);
            device.Property(entity => entity.AppVersion).HasMaxLength(30);
            device.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            device.HasIndex(entity => entity.PushToken).IsUnique();
            device.HasIndex(entity => entity.UserId);
        });
        modelBuilder.Entity<Question>(question =>
        {
            question.Property(entity => entity.Id).ValueGeneratedNever();
            question.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            question.HasOne<User>().WithMany().HasForeignKey(entity => entity.AuthorUserId);
            question.HasIndex(entity => new { entity.PatientId, entity.AnsweredAt });
        });
        modelBuilder.Entity<CareSignal>(signal =>
        {
            signal.Property(entity => entity.Kind).HasConversion<string>();
            signal.Property(entity => entity.Decision).HasConversion<string>();
            signal.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            signal.HasIndex(entity => new { entity.PatientId, entity.Kind, entity.SubjectKey, entity.WindowEnd })
                .IsUnique();
        });
    }
}
