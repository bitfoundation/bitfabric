using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261225105720_TenantMembershipLastUsedOn : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LastUsedOn",
            table: "TenantMemberships",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.UpdateData(
            table: "TenantMemberships",
            keyColumn: "Id",
            keyValue: new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e1"),
            column: "LastUsedOn",
            value: null);

        migrationBuilder.UpdateData(
            table: "TenantMemberships",
            keyColumn: "Id",
            keyValue: new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e2"),
            column: "LastUsedOn",
            value: null);

        migrationBuilder.UpdateData(
            table: "TenantMemberships",
            keyColumn: "Id",
            keyValue: new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e3"),
            column: "LastUsedOn",
            value: null);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LastUsedOn",
            table: "TenantMemberships");
    }
}
