using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224134721_Assistant : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Conversations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Segment = table.Column<int>(type: "integer", nullable: false),
                SegmentKey = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Conversations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Conversations_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Conversations_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AssistantMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                Segment = table.Column<int>(type: "integer", nullable: false),
                Seq = table.Column<long>(type: "bigint", nullable: false),
                From = table.Column<string>(type: "text", nullable: false),
                Content = table.Column<string>(type: "json", nullable: true),
                Reply = table.Column<string>(type: "json", nullable: true),
                ReplyToId = table.Column<Guid>(type: "uuid", nullable: true),
                Model = table.Column<string>(type: "text", nullable: true),
                InputTokens = table.Column<long>(type: "bigint", nullable: false),
                OutputTokens = table.Column<long>(type: "bigint", nullable: false),
                CacheReadTokens = table.Column<long>(type: "bigint", nullable: false),
                CacheWriteTokens = table.Column<long>(type: "bigint", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssistantMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssistantMessages_Conversations_ConversationId",
                    column: x => x.ConversationId,
                    principalTable: "Conversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AssistantTurns",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssistantTurns", x => x.MessageId);
                table.ForeignKey(
                    name: "FK_AssistantTurns_Conversations_ConversationId",
                    column: x => x.ConversationId,
                    principalTable: "Conversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AssistantMessages_ConversationId_CreatedAt",
            table: "AssistantMessages",
            columns: new[] { "ConversationId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_AssistantMessages_ConversationId_Seq",
            table: "AssistantMessages",
            columns: new[] { "ConversationId", "Seq" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssistantMessages_ReplyToId",
            table: "AssistantMessages",
            column: "ReplyToId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssistantTurns_ConversationId",
            table: "AssistantTurns",
            column: "ConversationId",
            unique: true,
            filter: "\"Status\" = 'Processing'");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_PatientId_UserId",
            table: "Conversations",
            columns: new[] { "PatientId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_UserId",
            table: "Conversations",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AssistantMessages");

        migrationBuilder.DropTable(
            name: "AssistantTurns");

        migrationBuilder.DropTable(
            name: "Conversations");
    }
}
