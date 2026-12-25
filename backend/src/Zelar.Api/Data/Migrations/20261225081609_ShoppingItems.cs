using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261225081609_ShoppingItems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ShoppingItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                NormalizedTitle = table.Column<string>(type: "text", nullable: false),
                Quantity = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Urgent = table.Column<bool>(type: "boolean", nullable: false),
                MedicationId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                ClaimedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ClaimedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DoneByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                DoneAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedVia = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RemovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                MergedIntoId = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShoppingItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_ShoppingItems_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ShoppingItems_PlanItems_MedicationId",
                    column: x => x.MedicationId,
                    principalTable: "PlanItems",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ShoppingItems_ShoppingItems_MergedIntoId",
                    column: x => x.MergedIntoId,
                    principalTable: "ShoppingItems",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ShoppingItems_Users_ClaimedByUserId",
                    column: x => x.ClaimedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ShoppingItems_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ShoppingItems_Users_DoneByUserId",
                    column: x => x.DoneByUserId,
                    principalTable: "Users",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_ClaimedByUserId",
            table: "ShoppingItems",
            column: "ClaimedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_CreatedByUserId",
            table: "ShoppingItems",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_DoneByUserId",
            table: "ShoppingItems",
            column: "DoneByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_Listed",
            table: "ShoppingItems",
            columns: new[] { "PatientId", "NormalizedTitle" },
            unique: true,
            filter: "\"Status\" IN ('Open', 'Claimed')");

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_MedicationId",
            table: "ShoppingItems",
            column: "MedicationId");

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_MergedIntoId",
            table: "ShoppingItems",
            column: "MergedIntoId");

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_PatientId_Status_Urgent_CreatedAt",
            table: "ShoppingItems",
            columns: new[] { "PatientId", "Status", "Urgent", "CreatedAt" },
            descending: new[] { false, false, true, false });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ShoppingItems");
    }
}
