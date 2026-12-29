using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelar.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261229022211_PatientChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PatientChecks",
            columns: table => new
            {
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                DueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PatientChecks", x => x.PatientId);
                table.ForeignKey(
                    name: "FK_PatientChecks_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Emergencies_ReceivedAt",
            table: "Emergencies",
            column: "ReceivedAt",
            filter: "\"ClosedAt\" IS NULL AND \"EscalatedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_PatientChecks_DueAt",
            table: "PatientChecks",
            column: "DueAt");

        // O canal é guardado como texto: uma linha de SMS, que já não existe no código, quebraria a leitura.
        migrationBuilder.Sql("""DELETE FROM "Deliveries" WHERE "Channel" = 'Sms'""");

        // O que muda num paciente o traz de volta às tarefas agendadas e é anunciado a todas as instâncias, no commit.
        migrationBuilder.Sql("""
            -- Quem for cadastrado enquanto isto roda espera, para não ficar sem a sua linha.
            LOCK TABLE "Patients" IN SHARE ROW EXCLUSIVE MODE;
            INSERT INTO "PatientChecks" ("PatientId", "DueAt") SELECT "Id", '-infinity' FROM "Patients";

            CREATE FUNCTION zelar_announce_care() RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE
                patient uuid;
            BEGIN
                IF TG_TABLE_NAME = 'Patients' THEN
                    patient := COALESCE(NEW."Id", OLD."Id");
                    IF TG_OP = 'INSERT' THEN
                        INSERT INTO "PatientChecks" ("PatientId", "DueAt") VALUES (patient, '-infinity');
                    END IF;
                ELSIF TG_TABLE_NAME = 'PlanItemVersions' THEN
                    SELECT "PatientId" INTO patient FROM "PlanItems"
                    WHERE "Id" = COALESCE(NEW."PlanItemId", OLD."PlanItemId");
                ELSE
                    patient := COALESCE(NEW."PatientId", OLD."PatientId");
                END IF;

                IF patient IS NOT NULL THEN
                    -- Travada mesmo se já for "já": sem isso, uma rodada marcaria a próxima hora sem ver esta mudança.
                    PERFORM 1 FROM "PatientChecks" WHERE "PatientId" = patient FOR NO KEY UPDATE;
                    UPDATE "PatientChecks" SET "DueAt" = '-infinity'
                    WHERE "PatientId" = patient AND "DueAt" > '-infinity';
                    PERFORM pg_notify('zelar_changes', 'care:' || patient);
                END IF;

                RETURN NULL;
            END $$;

            CREATE FUNCTION zelar_announce_knowledge() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_notify('zelar_changes', 'knowledge:' || COALESCE(NEW."PatientId", OLD."PatientId"));
                RETURN NULL;
            END $$;

            CREATE FUNCTION zelar_announce_member() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_notify('zelar_changes', 'members:' || COALESCE(NEW."PatientId", OLD."PatientId")
                    || ':' || COALESCE(NEW."UserId", OLD."UserId"));
                RETURN NULL;
            END $$;

            CREATE FUNCTION zelar_announce_inbox() RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE
                item "InboxItems" := COALESCE(NEW, OLD);
            BEGIN
                PERFORM pg_notify('zelar_changes', 'inbox:' || item."PatientId" || ':' || item."RecipientUserId");
                -- Quem já viu o alarme aparece na tela da emergência.
                IF item."SubjectType" = 'emergency' THEN
                    PERFORM pg_notify('zelar_changes', 'emergency:' || item."PatientId");
                END IF;

                RETURN NULL;
            END $$;

            CREATE FUNCTION zelar_announce_emergency() RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE
                patient uuid;
            BEGIN
                IF TG_TABLE_NAME = 'Emergencies' THEN
                    patient := COALESCE(NEW."PatientId", OLD."PatientId");
                ELSE
                    SELECT "PatientId" INTO patient FROM "Emergencies"
                    WHERE "Id" = COALESCE(NEW."EmergencyId", OLD."EmergencyId");
                END IF;

                IF patient IS NOT NULL THEN
                    PERFORM pg_notify('zelar_changes', 'emergency:' || patient);
                END IF;

                RETURN NULL;
            END $$;

            CREATE FUNCTION zelar_announce_delivery() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_notify('zelar_changes', 'delivery');
                RETURN NULL;
            END $$;

            CREATE FUNCTION zelar_announce_failed_delivery() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_notify('zelar_changes', 'emergency:' || "PatientId") FROM "InboxItems"
                WHERE "Id" = NEW."InboxItemId" AND "SubjectType" = 'emergency';
                RETURN NULL;
            END $$;
            """);
        foreach (var table in CareTables)
        {
            Announce(migrationBuilder, table, "care");
        }

        foreach (var table in KnowledgeTables)
        {
            Announce(migrationBuilder, table, "knowledge");
        }

        Announce(migrationBuilder, "Memberships", "member");
        Announce(migrationBuilder, "InboxItems", "inbox");
        Announce(migrationBuilder, "Emergencies", "emergency");
        Announce(migrationBuilder, "EmergencyResponses", "emergency");
        migrationBuilder.Sql("""
            CREATE TRIGGER announce_delivery AFTER INSERT ON "Deliveries"
                FOR EACH STATEMENT EXECUTE FUNCTION zelar_announce_delivery();
            CREATE TRIGGER announce_failed_delivery AFTER UPDATE ON "Deliveries"
                FOR EACH ROW WHEN (NEW."Status" = 'Failed' AND OLD."Status" <> 'Failed')
                EXECUTE FUNCTION zelar_announce_failed_delivery();
            """);
    }

    /// <summary>O que as tarefas agendadas leem ou as telas mostram, à parte dos avisos e da emergência.</summary>
    private static readonly string[] CareTables =
    [
        "Patients", "Consents", "Memberships", "CoverageWindows", "PlanItems", "PlanItemVersions", "CareRecords",
        "Shifts", "ShiftSeries", "ShiftRequests", "ShoppingItems", "Handoffs", "HandoffNotes",
    ];

    private static readonly string[] KnowledgeTables = ["PatientFacts", "CareRecords", "Handoffs", "HandoffNotes"];

    private static void Announce(MigrationBuilder migrationBuilder, string table, string subject) =>
        migrationBuilder.Sql($"""
            CREATE TRIGGER announce_{subject} AFTER INSERT OR UPDATE OR DELETE ON "{table}"
                FOR EACH ROW EXECUTE FUNCTION zelar_announce_{subject}();
            """);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Os gatilhos saem com as funções.
        migrationBuilder.Sql("""
            DROP FUNCTION zelar_announce_care, zelar_announce_knowledge, zelar_announce_member, zelar_announce_inbox,
                zelar_announce_emergency, zelar_announce_delivery, zelar_announce_failed_delivery CASCADE;
            """);
        migrationBuilder.DropTable(
            name: "PatientChecks");

        migrationBuilder.DropIndex(
            name: "IX_Emergencies_ReceivedAt",
            table: "Emergencies");
    }
}
