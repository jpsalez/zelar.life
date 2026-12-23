using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261223195737_Patients : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Patients",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FullName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Nickname = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                BirthDate = table.Column<DateOnly>(type: "date", nullable: false),
                Street = table.Column<string>(type: "text", nullable: false),
                Complement = table.Column<string>(type: "text", nullable: false),
                City = table.Column<string>(type: "text", nullable: false),
                HealthPlanName = table.Column<string>(type: "text", nullable: true),
                HealthPlanNumber = table.Column<string>(type: "text", nullable: true),
                Conditions = table.Column<string[]>(type: "text[]", nullable: false),
                Allergies = table.Column<string[]>(type: "text[]", nullable: false),
                Mobility = table.Column<string>(type: "text", nullable: false),
                Personality = table.Column<string>(type: "text", nullable: false),
                WakeUp = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                Bedtime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                TimeZone = table.Column<string>(type: "text", nullable: false),
                PlanVersion = table.Column<int>(type: "integer", nullable: false),
                DeleteAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Patients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Consents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                GivenAs = table.Column<string>(type: "text", nullable: false),
                GivenByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                GivenByName = table.Column<string>(type: "text", nullable: false),
                OnBehalfOf = table.Column<string>(type: "text", nullable: false),
                GivenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<string>(type: "text", nullable: false),
                HealthData = table.Column<bool>(type: "boolean", nullable: false),
                AiProcessing = table.Column<bool>(type: "boolean", nullable: false),
                Photos = table.Column<bool>(type: "boolean", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                SupersededAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Consents", x => x.Id);
                table.ForeignKey(
                    name: "FK_Consents_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CoverageWindows",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Days = table.Column<int[]>(type: "integer[]", nullable: false),
                From = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                To = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CoverageWindows", x => x.Id);
                table.ForeignKey(
                    name: "FK_CoverageWindows_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Memberships",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Roles = table.Column<string[]>(type: "text[]", nullable: false),
                Relation = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RemovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Memberships", x => x.Id);
                table.ForeignKey(
                    name: "FK_Memberships_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Memberships_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Consents_PatientId",
            table: "Consents",
            column: "PatientId",
            unique: true,
            filter: "\"RevokedAt\" IS NULL AND \"SupersededAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_CoverageWindows_PatientId",
            table: "CoverageWindows",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Memberships_PatientId",
            table: "Memberships",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Memberships_UserId_PatientId",
            table: "Memberships",
            columns: new[] { "UserId", "PatientId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Patients_DeleteAt",
            table: "Patients",
            column: "DeleteAt",
            filter: "\"DeleteAt\" IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_AuditEntries_Patients_PatientId",
            table: "AuditEntries",
            column: "PatientId",
            principalTable: "Patients",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AuditEntries_Patients_PatientId",
            table: "AuditEntries");

        migrationBuilder.DropTable(
            name: "Consents");

        migrationBuilder.DropTable(
            name: "CoverageWindows");

        migrationBuilder.DropTable(
            name: "Memberships");

        migrationBuilder.DropTable(
            name: "Patients");
    }
}
