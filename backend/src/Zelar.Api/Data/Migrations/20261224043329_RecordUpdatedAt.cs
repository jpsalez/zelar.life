using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224043329_RecordUpdatedAt : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "UpdatedAt",
            table: "CareRecords",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.CreateIndex(
            name: "IX_CareRecords_PatientId_UpdatedAt",
            table: "CareRecords",
            columns: new[] { "PatientId", "UpdatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CareRecords_PatientId_UpdatedAt",
            table: "CareRecords");

        migrationBuilder.DropColumn(
            name: "UpdatedAt",
            table: "CareRecords");
    }
}
