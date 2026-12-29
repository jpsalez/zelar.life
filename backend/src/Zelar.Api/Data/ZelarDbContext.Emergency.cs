using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Data;

public partial class ZelarDbContext
{
    public DbSet<Emergency> Emergencies => Set<Emergency>();
    public DbSet<EmergencyResponse> EmergencyResponses => Set<EmergencyResponse>();

    private static void ConfigureEmergency(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Emergency>(emergency =>
        {
            emergency.Property(entity => entity.Id).ValueGeneratedNever();
            emergency.Property(entity => entity.Reason).HasMaxLength(200);
            emergency.Property(entity => entity.Source).HasConversion<string>();
            emergency.Property(entity => entity.Outcome).HasConversion<string>();
            emergency.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            emergency.HasOne<User>().WithMany().HasForeignKey(entity => entity.TriggeredByUserId);
            // NO ACTION confere no fim do comando e deixa o expurgo apagar as duas.
            emergency.HasOne<Emergency>().WithMany().HasForeignKey(entity => entity.MergedIntoId)
                .OnDelete(DeleteBehavior.NoAction);
            // Uma aberta por paciente, inclusive em corrida.
            emergency.HasIndex(entity => entity.PatientId, "IX_Emergencies_Open").IsUnique()
                .HasFilter("\"ClosedAt\" IS NULL AND \"MergedIntoId\" IS NULL");
            emergency.HasIndex(entity => new { entity.PatientId, entity.StartedAt }).IsDescending(false, true);
            // As que ainda podem escalar, que as tarefas agendadas consultam a cada volta.
            emergency.HasIndex(entity => entity.ReceivedAt)
                .HasFilter("\"ClosedAt\" IS NULL AND \"EscalatedAt\" IS NULL");
        });
        modelBuilder.Entity<EmergencyResponse>(response =>
        {
            response.HasKey(entity => new { entity.EmergencyId, entity.UserId });
            response.Property(entity => entity.Action).HasConversion<string>();
            response.HasOne<Emergency>().WithMany(emergency => emergency.Responses)
                .HasForeignKey(entity => entity.EmergencyId);
            response.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
        });
    }
}
