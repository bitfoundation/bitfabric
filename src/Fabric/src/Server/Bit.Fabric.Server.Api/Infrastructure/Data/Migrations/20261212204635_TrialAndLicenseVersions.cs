using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261212204635_TrialAndLicenseVersions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CliVersion",
            table: "ProjectTrials",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TemplateVersion",
            table: "ProjectTrials",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CliVersion",
            table: "IssuedLicenses",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Country",
            table: "IssuedLicenses",
            type: "character varying(2)",
            maxLength: 2,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Options",
            table: "IssuedLicenses",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TemplateVersion",
            table: "IssuedLicenses",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CliVersion",
            table: "ProjectTrials");

        migrationBuilder.DropColumn(
            name: "TemplateVersion",
            table: "ProjectTrials");

        migrationBuilder.DropColumn(
            name: "CliVersion",
            table: "IssuedLicenses");

        migrationBuilder.DropColumn(
            name: "Country",
            table: "IssuedLicenses");

        migrationBuilder.DropColumn(
            name: "Options",
            table: "IssuedLicenses");

        migrationBuilder.DropColumn(
            name: "TemplateVersion",
            table: "IssuedLicenses");
    }
}
