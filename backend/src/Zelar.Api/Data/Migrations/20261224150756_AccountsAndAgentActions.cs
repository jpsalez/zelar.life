using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224150756_AccountsAndAgentActions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Accounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                What = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Involved = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Previous = table.Column<string>(type: "jsonb", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Accounts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Accounts_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Accounts_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentActions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Seq = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                Tool = table.Column<string>(type: "text", nullable: false),
                Level = table.Column<int>(type: "integer", nullable: false),
                EntityType = table.Column<string>(type: "text", nullable: false),
                EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                After = table.Column<string>(type: "jsonb", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UndoUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UndoneAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UndoneBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentActions", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentActions_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AgentActions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Accounts_AuthorUserId",
            table: "Accounts",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Accounts_PatientId_OccurredAt",
            table: "Accounts",
            columns: new[] { "PatientId", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentActions_EntityId",
            table: "AgentActions",
            column: "EntityId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentActions_MessageId",
            table: "AgentActions",
            column: "MessageId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentActions_PatientId_Seq",
            table: "AgentActions",
            columns: new[] { "PatientId", "Seq" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentActions_UserId",
            table: "AgentActions",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Accounts");

        migrationBuilder.DropTable(
            name: "AgentActions");
    }
}
