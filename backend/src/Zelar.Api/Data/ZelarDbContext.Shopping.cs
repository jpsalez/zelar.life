using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Shopping;

namespace Zelar.Api.Data;

public partial class ZelarDbContext
{
    public DbSet<ShoppingItem> ShoppingItems => Set<ShoppingItem>();

    private static void ConfigureShopping(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ShoppingItem>(item =>
        {
            item.Property(entity => entity.Id).ValueGeneratedNever();
            item.Property(entity => entity.Title).HasMaxLength(ShoppingChecks.MaxTitleLength);
            item.Property(entity => entity.Quantity).HasMaxLength(ShoppingChecks.MaxQuantityLength);
            item.Property(entity => entity.Notes).HasMaxLength(ShoppingChecks.MaxNotesLength);
            item.Property(entity => entity.Status).HasConversion<string>();
            item.Property(entity => entity.CreatedVia).HasConversion<string>();
            item.Property(entity => entity.Version).IsRowVersion();
            item.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            item.HasOne<User>().WithMany().HasForeignKey(entity => entity.CreatedByUserId);
            item.HasOne<User>().WithMany().HasForeignKey(entity => entity.ClaimedByUserId);
            item.HasOne<User>().WithMany().HasForeignKey(entity => entity.DoneByUserId);
            // NO ACTION confere no fim do comando e deixa o expurgo apagar tudo junto.
            item.HasOne<PlanItem>().WithMany().HasForeignKey(entity => entity.MedicationId)
                .OnDelete(DeleteBehavior.NoAction);
            item.HasOne<ShoppingItem>().WithMany().HasForeignKey(entity => entity.MergedIntoId)
                .OnDelete(DeleteBehavior.NoAction);
            // Um aberto por nome, inclusive em corrida (contrato 4.1).
            item.HasIndex(entity => new { entity.PatientId, entity.NormalizedTitle }, "IX_ShoppingItems_Listed")
                .IsUnique().HasFilter("\"Status\" IN ('Open', 'Claimed')");
            item.HasIndex(entity => new { entity.PatientId, entity.Status, entity.Urgent, entity.CreatedAt })
                .IsDescending(false, false, true, false);
        });
}
