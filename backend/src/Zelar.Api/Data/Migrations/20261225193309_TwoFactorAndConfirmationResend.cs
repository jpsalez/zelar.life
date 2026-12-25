using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261225193309_TwoFactorAndConfirmationResend : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset[]>(
            name: "ConfirmationsSentAt",
            table: "Users",
            type: "timestamp with time zone[]",
            nullable: false,
            defaultValue: new DateTimeOffset[0]);

        migrationBuilder.CreateTable(
            name: "TwoFactors",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Secret = table.Column<byte[]>(type: "bytea", nullable: false),
                EnabledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PendingUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastStep = table.Column<long>(type: "bigint", nullable: false),
                RecoveryCodeHashes = table.Column<string[]>(type: "text[]", nullable: false),
                ChallengeHash = table.Column<string>(type: "text", nullable: true),
                ChallengeExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwoFactors", x => x.UserId);
                table.ForeignKey(
                    name: "FK_TwoFactors_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TwoFactors_ChallengeHash",
            table: "TwoFactors",
            column: "ChallengeHash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TwoFactors");

        migrationBuilder.DropColumn(
            name: "ConfirmationsSentAt",
            table: "Users");
    }
}
