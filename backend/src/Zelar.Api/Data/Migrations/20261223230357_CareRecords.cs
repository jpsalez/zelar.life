using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261223230357_CareRecords : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CareRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                PlanItemId = table.Column<Guid>(type: "uuid", nullable: true),
                ScheduledDate = table.Column<DateOnly>(type: "date", nullable: true),
                ScheduledTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                Type = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: true),
                Note = table.Column<string>(type: "text", nullable: true),
                Data = table.Column<string>(type: "jsonb", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PlanVersion = table.Column<int>(type: "integer", nullable: true),
                Via = table.Column<string>(type: "text", nullable: false),
                OffShift = table.Column<bool>(type: "boolean", nullable: false),
                ByFamily = table.Column<bool>(type: "boolean", nullable: false),
                OverLimitReason = table.Column<string>(type: "text", nullable: true),
                Flags = table.Column<string[]>(type: "text[]", nullable: false),
                IsDuplicate = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeletedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CareRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_CareRecords_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CareRecords_PlanItems_PlanItemId",
                    column: x => x.PlanItemId,
                    principalTable: "PlanItems",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_CareRecords_PatientId_At",
            table: "CareRecords",
            columns: new[] { "PatientId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_CareRecords_PatientId_PlanItemId_At",
            table: "CareRecords",
            columns: new[] { "PatientId", "PlanItemId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_CareRecords_PatientId_PlanItemId_ScheduledDate_ScheduledTime",
            table: "CareRecords",
            columns: new[] { "PatientId", "PlanItemId", "ScheduledDate", "ScheduledTime" },
            unique: true,
            filter: "\"ScheduledTime\" IS NOT NULL AND \"DeletedAt\" IS NULL AND NOT \"IsDuplicate\"");

        migrationBuilder.CreateIndex(
            name: "IX_CareRecords_PatientId_ScheduledDate",
            table: "CareRecords",
            columns: new[] { "PatientId", "ScheduledDate" });

        migrationBuilder.CreateIndex(
            name: "IX_CareRecords_PlanItemId",
            table: "CareRecords",
            column: "PlanItemId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CareRecords");
    }
}
