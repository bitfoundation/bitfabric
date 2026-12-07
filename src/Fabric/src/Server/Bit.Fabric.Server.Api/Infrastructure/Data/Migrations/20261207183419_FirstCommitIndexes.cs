using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261207183419_FirstCommitIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_ProjectTrials_FirstCommit",
            table: "ProjectTrials",
            column: "FirstCommit");

        migrationBuilder.CreateIndex(
            name: "IX_IssuedLicenses_FirstCommit",
            table: "IssuedLicenses",
            column: "FirstCommit");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ProjectTrials_FirstCommit",
            table: "ProjectTrials");

        migrationBuilder.DropIndex(
            name: "IX_IssuedLicenses_FirstCommit",
            table: "IssuedLicenses");
    }
}
