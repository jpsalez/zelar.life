using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Pgvector;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261229005431_KnowledgeVectors : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:vector", ",,");

        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "HandoffNotes",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);

        migrationBuilder.CreateTable(
            name: "KnowledgeVectors",
            columns: table => new
            {
                Source = table.Column<string>(type: "text", nullable: false),
                SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                SourceVersion = table.Column<uint>(type: "xid", nullable: false),
                Embedding = table.Column<Vector>(type: "vector(768)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KnowledgeVectors", x => new { x.Source, x.SourceId });
                table.ForeignKey(
                    name: "FK_KnowledgeVectors_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeVectors_PatientId",
            table: "KnowledgeVectors",
            column: "PatientId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "KnowledgeVectors");

        migrationBuilder.DropColumn(
            name: "xmin",
            table: "HandoffNotes");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");
    }
}
