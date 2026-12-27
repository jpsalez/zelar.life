using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261227062513_PatientFactsReplaceMemory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PatientFacts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Words = table.Column<string>(type: "text", nullable: false),
                Search = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: false)
                    .Annotation("Npgsql:TsVectorConfig", "portuguese")
                    .Annotation("Npgsql:TsVectorProperties", new[] { "Text", "Words" }),
                AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Via = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReplacedById = table.Column<Guid>(type: "uuid", nullable: true),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PatientFacts", x => x.Id);
                table.ForeignKey(
                    name: "FK_PatientFacts_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PatientFacts_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PatientFacts_AuthorUserId",
            table: "PatientFacts",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_PatientFacts_PatientId_CreatedAt",
            table: "PatientFacts",
            columns: new[] { "PatientId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_PatientFacts_Search",
            table: "PatientFacts",
            column: "Search")
            .Annotation("Npgsql:IndexMethod", "GIN");

        // Cada linha do texto antigo vira um fato, e a que não cabe em um vira vários; o microssegundo a menos por
        // pedaço mantém a ordem.
        migrationBuilder.Sql(
            """
            INSERT INTO "PatientFacts" ("Id", "PatientId", "Text", "Words", "AuthorUserId", "Via", "CreatedAt")
            SELECT gen_random_uuid(), memory."PatientId", fact.text,
                btrim(regexp_replace(
                    translate(lower(fact.text), 'áàâãäéèêëíìîïóòôõöúùûüçñ', 'aaaaaeeeeiiiiooooouuuucn'),
                    '[^[:alnum:]]+', ' ', 'g')),
                memory."UpdatedBy", 'Form',
                memory."UpdatedAt" - (part.number * 100 + piece.number) * interval '1 microsecond'
            FROM "PatientMemories" AS memory
            CROSS JOIN LATERAL regexp_split_to_table(memory."Text", '\n') WITH ORDINALITY AS part(line, number)
            CROSS JOIN LATERAL regexp_matches(btrim(part.line, E' \t\r'), '\S{250}|.{1,250}(?:\s|$)', 'g')
                WITH ORDINALITY AS piece(match, number)
            CROSS JOIN LATERAL (SELECT btrim(piece.match[1]) AS text) AS fact
            WHERE fact.text <> '';
            """);
        // A ferramenta que confirmaria estas propostas não existe mais: elas vencem.
        migrationBuilder.Sql("""DELETE FROM "PendingActions" WHERE "Tool" = 'propose_memory_change';""");

        migrationBuilder.DropTable(
            name: "PatientMemories");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PatientFacts");

        migrationBuilder.CreateTable(
            name: "PatientMemories",
            columns: table => new
            {
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PatientMemories", x => x.PatientId);
                table.ForeignKey(
                    name: "FK_PatientMemories_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PatientMemories_Users_UpdatedBy",
                    column: x => x.UpdatedBy,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PatientMemories_UpdatedBy",
            table: "PatientMemories",
            column: "UpdatedBy");
    }
}
