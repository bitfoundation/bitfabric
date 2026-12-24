using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261223225006_DisabledUsers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DisabledOn",
            table: "Users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DisabledOn",
            table: "TenantMemberships",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.UpdateData(
            table: "TenantMemberships",
            keyColumn: "Id",
            keyValue: new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e1"),
            column: "DisabledOn",
            value: null);

        migrationBuilder.UpdateData(
            table: "TenantMemberships",
            keyColumn: "Id",
            keyValue: new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e2"),
            column: "DisabledOn",
            value: null);

        migrationBuilder.UpdateData(
            table: "TenantMemberships",
            keyColumn: "Id",
            keyValue: new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e3"),
            column: "DisabledOn",
            value: null);

        migrationBuilder.UpdateData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4"),
            column: "DisabledOn",
            value: null);

        migrationBuilder.UpdateData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5"),
            column: "DisabledOn",
            value: null);

        migrationBuilder.UpdateData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"),
            column: "DisabledOn",
            value: null);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DisabledOn",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DisabledOn",
            table: "TenantMemberships");
    }
}
