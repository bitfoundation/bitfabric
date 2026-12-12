using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261211162339_RenameDemoGroupToMembers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            table: "Roles",
            keyColumn: "Id",
            keyValue: new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8"),
            columns: new[] { "Name", "NormalizedName" },
            values: new object[] { "members", "MEMBERS" });

        // Each team has a group of its own by that name, not only the seeded one.
        migrationBuilder.Sql("""UPDATE "Roles" SET "Name" = 'members', "NormalizedName" = 'MEMBERS' WHERE "NormalizedName" = 'DEMO'""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            table: "Roles",
            keyColumn: "Id",
            keyValue: new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8"),
            columns: new[] { "Name", "NormalizedName" },
            values: new object[] { "demo", "DEMO" });

        migrationBuilder.Sql("""UPDATE "Roles" SET "Name" = 'demo', "NormalizedName" = 'DEMO' WHERE "NormalizedName" = 'MEMBERS'""");
    }
}
