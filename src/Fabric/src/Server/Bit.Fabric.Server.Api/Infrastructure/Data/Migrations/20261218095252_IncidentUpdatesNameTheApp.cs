using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261218095252_IncidentUpdatesNameTheApp : Migration
{
    /// <summary>The first update of an automatic incident as it read before, in each language, and as it reads now.</summary>
    private static readonly (string Before, string After)[] opened =
    [
        (@"^bit Fabric saw (.*?) fail in two checks in a row\.", @"\1 failed two checks in a row."),
        (@"^رصد bit Fabric فشل (.*?) في فحصين متتاليين\.", @"فشل \1 في فحصين متتاليين."),
        (@"^bit Fabric så (.*?) fejle i to tjek i træk\.", @"\1 fejlede i to tjek i træk."),
        (@"^bit Fabric hat gesehen, dass (.*?) bei zwei Prüfungen hintereinander fehlgeschlagen ist\.", @"\1 ist bei zwei Prüfungen hintereinander fehlgeschlagen."),
        (@"^bit Fabric vio fallar (.*?) en dos comprobaciones seguidas\.", @"\1 falló en dos comprobaciones seguidas."),
        (@"^bit Fabric دید که (.*?) در دو بررسی پشت سر هم ناموفق بود\.", @"\1 در دو بررسی پشت سر هم ناموفق بود."),
        (@"^bit Fabric a vu (.*?) échouer à deux vérifications d'affilée\.", @"\1 a échoué à deux vérifications d'affilée."),
        (@"^bit Fabric ने (.*?) को लगातार दो जाँचों में विफल होते देखा।", @"\1 लगातार दो जाँचों में विफल रहा।"),
        (@"^bit Fabric zag (.*?) falen in twee controles achter elkaar\.", @"\1 faalde in twee controles achter elkaar."),
        (@"^bit Fabric såg (.*?) misslyckas i två kontroller i rad\.", @"\1 misslyckades i två kontroller i rad."),
        (@"^bit Fabric 发现 (.*?) 连续两次检查失败。", @"\1 连续两次检查失败。")
    ];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        var rewritten = "translation.value->>'Text'";
        foreach (var (before, after) in opened)
        {
            rewritten = $"regexp_replace({rewritten}, '{before.Replace("'", "''")}', '{after.Replace("'", "''")}')";
        }

        // Only bit Fabric's own updates. Where one left the app itself unnamed, its text starts with a space or holds two in a row.
        migrationBuilder.Sql($$"""
            UPDATE "ProjectIncidents" AS incident
            SET "Updates" = (
                SELECT jsonb_agg(CASE WHEN entry.value->>'Author' IS NULL
                    THEN jsonb_set(entry.value, '{Text}', COALESCE((
                        SELECT jsonb_agg(COALESCE(jsonb_set(translation.value, '{Text}', to_jsonb(CASE
                            WHEN fixed.text LIKE ' %' THEN monitoring."Name" || fixed.text
                            WHEN position('  ' IN fixed.text) > 0 THEN overlay(fixed.text PLACING ' ' || monitoring."Name" || ' ' FROM position('  ' IN fixed.text) FOR 2)
                            ELSE fixed.text END)), translation.value) ORDER BY translation.ordinality)
                        FROM jsonb_array_elements(entry.value->'Text') WITH ORDINALITY AS translation(value, ordinality)
                        CROSS JOIN LATERAL (SELECT {{rewritten}} AS text) AS fixed), '[]'))
                    ELSE entry.value END ORDER BY entry.ordinality)
                FROM jsonb_array_elements(incident."Updates") WITH ORDINALITY AS entry(value, ordinality))
            FROM "Monitorings" AS monitoring
            WHERE monitoring."Id" = incident."MonitoringId" AND incident."IsAutomatic" AND jsonb_array_length(incident."Updates") > 0
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The version before reads the new texts as well.
    }
}
