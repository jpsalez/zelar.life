using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224112526_Emergency : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Emergencies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                TriggeredByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Source = table.Column<string>(type: "text", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CheckClock = table.Column<bool>(type: "boolean", nullable: false),
                RangAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EscalatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClosedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                Outcome = table.Column<string>(type: "text", nullable: true),
                MergedIntoId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Emergencies", x => x.Id);
                table.ForeignKey(
                    name: "FK_Emergencies_Emergencies_MergedIntoId",
                    column: x => x.MergedIntoId,
                    principalTable: "Emergencies",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Emergencies_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Emergencies_Users_TriggeredByUserId",
                    column: x => x.TriggeredByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EmergencyResponses",
            columns: table => new
            {
                EmergencyId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "text", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmergencyResponses", x => new { x.EmergencyId, x.UserId });
                table.ForeignKey(
                    name: "FK_EmergencyResponses_Emergencies_EmergencyId",
                    column: x => x.EmergencyId,
                    principalTable: "Emergencies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EmergencyResponses_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Emergencies_MergedIntoId",
            table: "Emergencies",
            column: "MergedIntoId");

        migrationBuilder.CreateIndex(
            name: "IX_Emergencies_Open",
            table: "Emergencies",
            column: "PatientId",
            unique: true,
            filter: "\"ClosedAt\" IS NULL AND \"MergedIntoId\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Emergencies_PatientId_StartedAt",
            table: "Emergencies",
            columns: new[] { "PatientId", "StartedAt" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "IX_Emergencies_TriggeredByUserId",
            table: "Emergencies",
            column: "TriggeredByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_EmergencyResponses_UserId",
            table: "EmergencyResponses",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EmergencyResponses");

        migrationBuilder.DropTable(
            name: "Emergencies");
    }
}
