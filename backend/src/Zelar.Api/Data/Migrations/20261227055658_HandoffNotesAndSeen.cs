using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261227055658_HandoffNotesAndSeen : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "SeenAt",
            table: "InboxItems",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "HandoffAudios",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                ShiftId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentType = table.Column<string>(type: "text", nullable: false),
                SizeBytes = table.Column<int>(type: "integer", nullable: false),
                Seconds = table.Column<int>(type: "integer", nullable: false),
                StorageKey = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HandoffAudios", x => x.Id);
                table.ForeignKey(
                    name: "FK_HandoffAudios_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_HandoffAudios_Shifts_ShiftId",
                    column: x => x.ShiftId,
                    principalTable: "Shifts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "HandoffNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                ShiftId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HandoffNotes", x => x.Id);
                table.ForeignKey(
                    name: "FK_HandoffNotes_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_HandoffNotes_Shifts_ShiftId",
                    column: x => x.ShiftId,
                    principalTable: "Shifts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HandoffAudios_PatientId",
            table: "HandoffAudios",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_HandoffAudios_ShiftId",
            table: "HandoffAudios",
            column: "ShiftId");

        migrationBuilder.CreateIndex(
            name: "IX_HandoffNotes_PatientId",
            table: "HandoffNotes",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_HandoffNotes_ShiftId",
            table: "HandoffNotes",
            column: "ShiftId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "HandoffAudios");

        migrationBuilder.DropTable(
            name: "HandoffNotes");

        migrationBuilder.DropColumn(
            name: "SeenAt",
            table: "InboxItems");
    }
}
