using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261224082429_Inbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CareSignals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                SubjectKey = table.Column<string>(type: "text", nullable: false),
                WindowEnd = table.Column<DateOnly>(type: "date", nullable: false),
                Evidence = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                Decision = table.Column<string>(type: "text", nullable: true),
                DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CareSignals", x => x.Id);
                table.ForeignKey(
                    name: "FK_CareSignals_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "InboxItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RecipientUserId = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                SubjectType = table.Column<string>(type: "text", nullable: false),
                SubjectId = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Detail = table.Column<string>(type: "text", nullable: false),
                Link = table.Column<string>(type: "text", nullable: false),
                HappenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Pending = table.Column<bool>(type: "boolean", nullable: false),
                Alert = table.Column<bool>(type: "boolean", nullable: false),
                Outcome = table.Column<string>(type: "text", nullable: true),
                DedupKey = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InboxItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_InboxItems_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_InboxItems_Users_RecipientUserId",
                    column: x => x.RecipientUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Questions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AnswerText = table.Column<string>(type: "text", nullable: true),
                AnsweredByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                AnsweredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Questions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Questions_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Questions_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Deliveries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InboxItemId = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                DeviceId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Error = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Deliveries", x => x.Id);
                table.ForeignKey(
                    name: "FK_Deliveries_InboxItems_InboxItemId",
                    column: x => x.InboxItemId,
                    principalTable: "InboxItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CareSignals_PatientId_Kind_SubjectKey_WindowEnd",
            table: "CareSignals",
            columns: new[] { "PatientId", "Kind", "SubjectKey", "WindowEnd" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Deliveries_InboxItemId_Channel_DeviceId",
            table: "Deliveries",
            columns: new[] { "InboxItemId", "Channel", "DeviceId" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_InboxItems_DedupKey",
            table: "InboxItems",
            column: "DedupKey");

        migrationBuilder.CreateIndex(
            name: "IX_InboxItems_PatientId",
            table: "InboxItems",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_InboxItems_RecipientUserId_DedupKey",
            table: "InboxItems",
            columns: new[] { "RecipientUserId", "DedupKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InboxItems_RecipientUserId_ResolvedAt_CreatedAt",
            table: "InboxItems",
            columns: new[] { "RecipientUserId", "ResolvedAt", "CreatedAt" },
            descending: new[] { false, false, true });

        migrationBuilder.CreateIndex(
            name: "IX_InboxItems_SubjectType_SubjectId",
            table: "InboxItems",
            columns: new[] { "SubjectType", "SubjectId" });

        migrationBuilder.CreateIndex(
            name: "IX_Questions_AuthorUserId",
            table: "Questions",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Questions_PatientId_AnsweredAt",
            table: "Questions",
            columns: new[] { "PatientId", "AnsweredAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CareSignals");

        migrationBuilder.DropTable(
            name: "Deliveries");

        migrationBuilder.DropTable(
            name: "Questions");

        migrationBuilder.DropTable(
            name: "InboxItems");
    }
}
