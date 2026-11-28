using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <summary>
/// Gives the accounts that already exist the lookup key AppLookupNormalizer gives new ones: no +tag, and no dots in a
/// Gmail address, whose googlemail.com is gmail.com (bitfabric-internal/specs/accounts.md). Only addresses with a + or at
/// Gmail change. An account whose new key another account already has, or would get, keeps its old one, so the unique
/// index on NormalizedEmail holds and two accounts that exist stay two; only new aliases are stopped.
/// </summary>
public partial class _20261128171543_CanonicalEmails : Migration
{
    // The address's parts, upper-cased as the normalizer does: the part before the last @, and the domain after it
    private const string Parts = """
        SELECT "Id",
               upper(left("Email", length("Email") - strpos(reverse("Email"), '@'))) AS "Local",
               upper(right("Email", strpos(reverse("Email"), '@') - 1)) AS "Domain"
        FROM "Users"
        WHERE "Email" IS NOT NULL AND strpos("Email", '@') > 1
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql($$"""
            WITH parts AS ({{Parts}}),
            untagged AS (
                SELECT "Id", "Domain",
                       CASE WHEN strpos("Local", '+') > 1 THEN left("Local", strpos("Local", '+') - 1) ELSE "Local" END AS "Local"
                FROM parts
            ),
            canonical AS (
                SELECT "Id",
                       CASE WHEN "Domain" IN ('GMAIL.COM', 'GOOGLEMAIL.COM')
                            THEN replace("Local", '.', '') || '@GMAIL.COM'
                            ELSE "Local" || '@' || "Domain"
                       END AS "Key"
                FROM untagged
            )
            UPDATE "Users" AS u
            SET "NormalizedEmail" = c."Key"
            FROM canonical AS c
            WHERE u."Id" = c."Id"
              AND u."NormalizedEmail" IS DISTINCT FROM c."Key"
              AND NOT EXISTS (SELECT 1 FROM "Users" AS other WHERE other."Id" <> u."Id" AND other."NormalizedEmail" = c."Key")
              AND (SELECT count(*) FROM canonical AS same WHERE same."Key" = c."Key") = 1;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Back to the address upper-cased, as Identity's own normalizer keys it, where that key is free
        migrationBuilder.Sql("""
            UPDATE "Users" AS u
            SET "NormalizedEmail" = upper(u."Email")
            WHERE u."Email" IS NOT NULL
              AND u."NormalizedEmail" IS DISTINCT FROM upper(u."Email")
              AND NOT EXISTS (SELECT 1 FROM "Users" AS other WHERE other."Id" <> u."Id" AND other."NormalizedEmail" = upper(u."Email"));
            """);
    }
}
