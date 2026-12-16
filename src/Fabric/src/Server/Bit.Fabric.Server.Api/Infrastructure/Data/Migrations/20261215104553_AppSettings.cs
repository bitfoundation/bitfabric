using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261215104553_AppSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AppSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                Key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Value = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_AppSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_Key",
            table: "AppSettings",
            column: "Key",
            unique: true,
            filter: "\"TenantId\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_Key_TenantId",
            table: "AppSettings",
            columns: new[] { "Key", "TenantId" },
            unique: true,
            filter: "\"TenantId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_TenantId",
            table: "AppSettings",
            column: "TenantId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AppSettings");
    }
}
