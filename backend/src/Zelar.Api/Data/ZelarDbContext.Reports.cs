using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Reports;

namespace Zelar.Api.Data;

public partial class ZelarDbContext
{
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportLink> ReportLinks => Set<ReportLink>();

    private static void ConfigureReports(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Report>(report =>
        {
            report.Property(entity => entity.Type).HasConversion<string>();
            report.Property(entity => entity.Header).HasColumnType("jsonb").HasConversion(
                header => JsonSerializer.Serialize(header, ApiJson.Options),
                json => JsonSerializer.Deserialize<ReportHeader>(json, ApiJson.Options)!);
            StoreAsJsonb(report.Property(entity => entity.Blocks));
            StoreAsJsonb(report.Property(entity => entity.Sources));
            StoreAsJsonb(report.Property(entity => entity.Questions));
            StoreAsJsonb(report.Property(entity => entity.AccountIds));
            report.Property(entity => entity.AiDraft).HasColumnType("jsonb");
            report.Property(entity => entity.Snapshot).HasColumnType("jsonb");
            report.Property(entity => entity.Version).IsRowVersion();
            report.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            report.HasOne<User>().WithMany().HasForeignKey(entity => entity.CreatedByUserId);
            report.HasIndex(entity => new { entity.PatientId, entity.CreatedAt }).IsDescending(false, true);
            report.HasIndex(entity => entity.ExpiresAt);
        });
        modelBuilder.Entity<ReportLink>(link =>
        {
            link.HasOne<Report>().WithMany().HasForeignKey(entity => entity.ReportId);
            link.HasOne<User>().WithMany().HasForeignKey(entity => entity.CreatedByUserId);
            link.HasIndex(entity => entity.ReportId).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
        });
    }
}
