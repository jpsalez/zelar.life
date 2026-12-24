using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224162542_PendingActions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<DateTimeOffset>(
            name: "UndoUntil",
            table: "AgentActions",
            type: "timestamp with time zone",
            nullable: true,
            oldClrType: typeof(DateTimeOffset),
            oldType: "timestamp with time zone");

        migrationBuilder.AddColumn<string>(
            name: "Before",
            table: "AgentActions",
            type: "jsonb",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PendingActions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                Tool = table.Column<string>(type: "text", nullable: false),
                Command = table.Column<string>(type: "json", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PendingActions", x => x.Id);
                table.ForeignKey(
                    name: "FK_PendingActions_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PendingActions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PendingActions_MessageId",
            table: "PendingActions",
            column: "MessageId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PendingActions_PatientId",
            table: "PendingActions",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_PendingActions_UserId",
            table: "PendingActions",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PendingActions");

        migrationBuilder.DropColumn(
            name: "Before",
            table: "AgentActions");

        migrationBuilder.AlterColumn<DateTimeOffset>(
            name: "UndoUntil",
            table: "AgentActions",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
            oldClrType: typeof(DateTimeOffset),
            oldType: "timestamp with time zone",
            oldNullable: true);
    }
}
