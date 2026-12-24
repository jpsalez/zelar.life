using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224125237_Push : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Deliveries_InboxItemId_Channel_DeviceId",
            table: "Deliveries");

        migrationBuilder.AddColumn<string>(
            name: "Signal",
            table: "Deliveries",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "Devices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                PushToken = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                Platform = table.Column<string>(type: "text", nullable: false),
                AppVersion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                LastSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Devices", x => x.Id);
                table.ForeignKey(
                    name: "FK_Devices_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Deliveries_InboxItemId_Channel_DeviceId_Signal",
            table: "Deliveries",
            columns: new[] { "InboxItemId", "Channel", "DeviceId", "Signal" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_Deliveries_NextAttemptAt",
            table: "Deliveries",
            column: "NextAttemptAt",
            filter: "\"Status\" = 'Queued'");

        migrationBuilder.CreateIndex(
            name: "IX_Devices_PushToken",
            table: "Devices",
            column: "PushToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Devices_UserId",
            table: "Devices",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Devices");

        migrationBuilder.DropIndex(
            name: "IX_Deliveries_InboxItemId_Channel_DeviceId_Signal",
            table: "Deliveries");

        migrationBuilder.DropIndex(
            name: "IX_Deliveries_NextAttemptAt",
            table: "Deliveries");

        migrationBuilder.DropColumn(
            name: "Signal",
            table: "Deliveries");

        migrationBuilder.CreateIndex(
            name: "IX_Deliveries_InboxItemId_Channel_DeviceId",
            table: "Deliveries",
            columns: new[] { "InboxItemId", "Channel", "DeviceId" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);
    }
}
