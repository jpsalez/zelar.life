using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261223200925_Invitations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Invitations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Relation = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Roles = table.Column<string[]>(type: "text[]", nullable: false),
                Contact = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                CodeHash = table.Column<string>(type: "text", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AcceptedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                CanceledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeclinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeclineNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invitations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Invitations_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Invitations_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_CodeHash",
            table: "Invitations",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_CreatedByUserId",
            table: "Invitations",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_PatientId_Contact",
            table: "Invitations",
            columns: new[] { "PatientId", "Contact" },
            unique: true,
            filter: "\"AcceptedAt\" IS NULL AND \"CanceledAt\" IS NULL AND \"DeclinedAt\" IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Invitations");
    }
}
