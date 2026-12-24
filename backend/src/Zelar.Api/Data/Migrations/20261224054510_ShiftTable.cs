using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224054510_ShiftTable : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Shifts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                PlannedStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PlannedEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                StartCreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                EndCreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                StartReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                EndReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                StartRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CanceledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Unscheduled = table.Column<bool>(type: "boolean", nullable: false),
                AutoClosed = table.Column<bool>(type: "boolean", nullable: false),
                CheckTime = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Shifts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Shifts_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Shifts_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Shifts_PatientId_PlannedStart",
            table: "Shifts",
            columns: new[] { "PatientId", "PlannedStart" });

        migrationBuilder.CreateIndex(
            name: "IX_Shifts_UserId_Active",
            table: "Shifts",
            column: "UserId",
            unique: true,
            filter: "\"StartedAt\" IS NOT NULL AND \"EndedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Shifts_UserId_PlannedStart",
            table: "Shifts",
            columns: new[] { "UserId", "PlannedStart" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Shifts");
    }
}
