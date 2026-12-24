using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224061904_ScheduleTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "AgreementOnFile",
            table: "Shifts",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "CancelReason",
            table: "Shifts",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Note",
            table: "Shifts",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "SeriesId",
            table: "Shifts",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ShiftRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                End = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Note = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ShiftId = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShiftRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_ShiftRequests_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ShiftRequests_Shifts_ShiftId",
                    column: x => x.ShiftId,
                    principalTable: "Shifts",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ShiftRequests_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ShiftSeries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                CaregiverUserId = table.Column<Guid>(type: "uuid", nullable: false),
                FirstDate = table.Column<DateOnly>(type: "date", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                Repeat = table.Column<string>(type: "jsonb", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: true),
                Note = table.Column<string>(type: "text", nullable: true),
                AgreementOnFile = table.Column<bool>(type: "boolean", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                GeneratedThrough = table.Column<DateOnly>(type: "date", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShiftSeries", x => x.Id);
                table.ForeignKey(
                    name: "FK_ShiftSeries_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ShiftSeries_Users_CaregiverUserId",
                    column: x => x.CaregiverUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Shifts_SeriesId_LocalDate",
            table: "Shifts",
            columns: new[] { "SeriesId", "LocalDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShiftRequests_PatientId_UserId_Start_End",
            table: "ShiftRequests",
            columns: new[] { "PatientId", "UserId", "Start", "End" },
            unique: true,
            filter: "\"Status\" = 'Pending'");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftRequests_ShiftId",
            table: "ShiftRequests",
            column: "ShiftId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftRequests_UserId",
            table: "ShiftRequests",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftSeries_CaregiverUserId",
            table: "ShiftSeries",
            column: "CaregiverUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftSeries_PatientId",
            table: "ShiftSeries",
            column: "PatientId");

        migrationBuilder.AddForeignKey(
            name: "FK_Shifts_ShiftSeries_SeriesId",
            table: "Shifts",
            column: "SeriesId",
            principalTable: "ShiftSeries",
            principalColumn: "Id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Shifts_ShiftSeries_SeriesId",
            table: "Shifts");

        migrationBuilder.DropTable(
            name: "ShiftRequests");

        migrationBuilder.DropTable(
            name: "ShiftSeries");

        migrationBuilder.DropIndex(
            name: "IX_Shifts_SeriesId_LocalDate",
            table: "Shifts");

        migrationBuilder.DropColumn(
            name: "AgreementOnFile",
            table: "Shifts");

        migrationBuilder.DropColumn(
            name: "CancelReason",
            table: "Shifts");

        migrationBuilder.DropColumn(
            name: "Note",
            table: "Shifts");

        migrationBuilder.DropColumn(
            name: "SeriesId",
            table: "Shifts");
    }
}
