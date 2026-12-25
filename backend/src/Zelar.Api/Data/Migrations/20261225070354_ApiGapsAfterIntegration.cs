using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261225070354_ApiGapsAfterIntegration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ConfirmedAt",
            table: "ShiftSeries",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "NoCoverage",
            table: "Patients",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_EntityId",
            table: "AuditEntries",
            column: "EntityId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AuditEntries_EntityId",
            table: "AuditEntries");

        migrationBuilder.DropColumn(
            name: "ConfirmedAt",
            table: "ShiftSeries");

        migrationBuilder.DropColumn(
            name: "NoCoverage",
            table: "Patients");
    }
}
