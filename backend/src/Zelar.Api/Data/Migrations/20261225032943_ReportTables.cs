using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261225032943_ReportTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Reports",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                To = table.Column<DateOnly>(type: "date", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                ByResponsible = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Header = table.Column<string>(type: "jsonb", nullable: false),
                Blocks = table.Column<string>(type: "jsonb", nullable: false),
                Sources = table.Column<string>(type: "jsonb", nullable: false),
                Questions = table.Column<string>(type: "jsonb", nullable: false),
                AccountIds = table.Column<string>(type: "jsonb", nullable: false),
                WithoutAi = table.Column<bool>(type: "boolean", nullable: false),
                Incomplete = table.Column<bool>(type: "boolean", nullable: false),
                AiDraft = table.Column<string>(type: "jsonb", nullable: true),
                KnowledgeVersion = table.Column<string>(type: "text", nullable: true),
                Model = table.Column<string>(type: "text", nullable: true),
                Snapshot = table.Column<string>(type: "jsonb", nullable: true),
                ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Reports", x => x.Id);
                table.ForeignKey(
                    name: "FK_Reports_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Reports_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReportLinks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReportLinks_Reports_ReportId",
                    column: x => x.ReportId,
                    principalTable: "Reports",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReportLinks_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ReportLinks_CreatedByUserId",
            table: "ReportLinks",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReportLinks_ReportId",
            table: "ReportLinks",
            column: "ReportId",
            unique: true,
            filter: "\"RevokedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Reports_CreatedByUserId",
            table: "Reports",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Reports_ExpiresAt",
            table: "Reports",
            column: "ExpiresAt");

        migrationBuilder.CreateIndex(
            name: "IX_Reports_PatientId_CreatedAt",
            table: "Reports",
            columns: new[] { "PatientId", "CreatedAt" },
            descending: new[] { false, true });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ReportLinks");

        migrationBuilder.DropTable(
            name: "Reports");
    }
}
