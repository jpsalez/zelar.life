using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <summary>Todo familiar é cuidador: completa os vínculos e os convites pendentes.</summary>
public partial class _20261227050015_FamilyCaresToo : Migration
{
    // Quem não tinha "cuidador" é familiar ou um responsável sozinho: os dois ficam com "familiar".
    private const string Complete = """
        "Roles" = array_remove(ARRAY[
            CASE WHEN 'Responsible' = ANY("Roles") THEN 'Responsible' END,
            'Caregiver',
            CASE WHEN 'Family' = ANY("Roles") OR NOT 'Caregiver' = ANY("Roles") THEN 'Family' END], NULL)
        """;

    public const string Sql = $"""
        UPDATE "Memberships" SET {Complete};
        UPDATE "Invitations" SET {Complete}
        WHERE "AcceptedAt" IS NULL AND "DeclinedAt" IS NULL AND "CanceledAt" IS NULL;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Sql);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
