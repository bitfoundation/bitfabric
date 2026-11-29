using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261129103028_AddDeploymentSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Settings",
            table: "ProjectStarts",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SettingsBefore",
            table: "ProjectStarts",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TemplateVersion",
            table: "ProjectStarts",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Settings",
            table: "ProjectStarts");

        migrationBuilder.DropColumn(
            name: "SettingsBefore",
            table: "ProjectStarts");

        migrationBuilder.DropColumn(
            name: "TemplateVersion",
            table: "ProjectStarts");
    }
}
