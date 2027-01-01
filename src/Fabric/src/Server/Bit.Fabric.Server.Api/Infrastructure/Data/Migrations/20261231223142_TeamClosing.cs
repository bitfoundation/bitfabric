using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261231223142_TeamClosing : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DeletionOn",
            table: "Tenants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DeletionReminderSentOn",
            table: "Tenants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.UpdateData(
            table: "Tenants",
            keyColumn: "Id",
            keyValue: new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"),
            columns: new[] { "DeletionOn", "DeletionReminderSentOn" },
            values: new object[] { null, null });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DeletionOn",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "DeletionReminderSentOn",
            table: "Tenants");
    }
}
