using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224070443_HandoffTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Handoffs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                ShiftId = table.Column<Guid>(type: "uuid", nullable: false),
                FromUserId = table.Column<Guid>(type: "uuid", nullable: false),
                ToUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ShiftStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ShiftEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OriginalSummary = table.Column<string>(type: "text", nullable: false),
                Summary = table.Column<string>(type: "text", nullable: false),
                SummaryEditedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                Note = table.Column<string>(type: "text", nullable: true),
                Pending = table.Column<string>(type: "jsonb", nullable: false),
                Upcoming = table.Column<string>(type: "jsonb", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ClosedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ClosedBySystem = table.Column<bool>(type: "boolean", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Handoffs", x => x.Id);
                table.ForeignKey(
                    name: "FK_Handoffs_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Handoffs_Shifts_ShiftId",
                    column: x => x.ShiftId,
                    principalTable: "Shifts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlanChangesSeen",
            columns: table => new
            {
                PlanItemVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                SeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanChangesSeen", x => new { x.PlanItemVersionId, x.UserId });
                table.ForeignKey(
                    name: "FK_PlanChangesSeen_PlanItemVersions_PlanItemVersionId",
                    column: x => x.PlanItemVersionId,
                    principalTable: "PlanItemVersions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PlanChangesSeen_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "HandoffAcks",
            columns: table => new
            {
                HandoffId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HandoffAcks", x => new { x.HandoffId, x.UserId });
                table.ForeignKey(
                    name: "FK_HandoffAcks_Handoffs_HandoffId",
                    column: x => x.HandoffId,
                    principalTable: "Handoffs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_HandoffAcks_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HandoffAcks_UserId",
            table: "HandoffAcks",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Handoffs_PatientId_SentAt",
            table: "Handoffs",
            columns: new[] { "PatientId", "SentAt" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "IX_Handoffs_ShiftId",
            table: "Handoffs",
            column: "ShiftId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlanChangesSeen_UserId",
            table: "PlanChangesSeen",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "HandoffAcks");

        migrationBuilder.DropTable(
            name: "PlanChangesSeen");

        migrationBuilder.DropTable(
            name: "Handoffs");
    }
}
