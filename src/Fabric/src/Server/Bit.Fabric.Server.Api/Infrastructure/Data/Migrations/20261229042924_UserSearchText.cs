using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261229042924_UserSearchText : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SearchText",
            table: "Users",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.UpdateData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4"),
            column: "SearchText",
            value: "store tenant user\nstore-user\nstore-user@bitfabric.co\n");

        migrationBuilder.UpdateData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5"),
            column: "SearchText",
            value: "store tenant admin\nstore-admin\nstore-admin@bitfabric.co\n");

        migrationBuilder.UpdateData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"),
            column: "SearchText",
            value: "bit.fabric test account\ntest\ntest@bitfabric.co\n+31684207362");

        // The users there already are: the same text as StringExtensions.ToSearchText makes of a user saved from now on.
        migrationBuilder.Sql("""
            UPDATE "Users" SET "SearchText" = lower(translate(
                regexp_replace(
                    normalize(concat("FullName", E'\n', "UserName", E'\n', "Email", E'\n', "PhoneNumber"), NFD),
                    '[\u00AD\u0300-\u036F\u0640\u064B-\u065F\u0670\u200B-\u200F]', '', 'g'),
                U&'\064A\0649\0643\0131', U&'\06CC\06CC\06A9i'))
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SearchText",
            table: "Users");
    }
}
