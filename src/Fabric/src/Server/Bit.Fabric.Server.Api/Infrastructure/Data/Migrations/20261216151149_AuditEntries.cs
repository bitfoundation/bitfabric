using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261216151149_AuditEntries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuditEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ItemType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ItemId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ItemTitle = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                AboutUserId = table.Column<Guid>(type: "uuid", nullable: true),
                Changes = table.Column<string>(type: "jsonb", nullable: false),
                Device = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Ip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Alerted = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEntries", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_AboutUserId_At",
            table: "AuditEntries",
            columns: new[] { "AboutUserId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_At",
            table: "AuditEntries",
            column: "At");

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_ItemType_ItemId_At",
            table: "AuditEntries",
            columns: new[] { "ItemType", "ItemId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_TenantId_At",
            table: "AuditEntries",
            columns: new[] { "TenantId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_UserId_At",
            table: "AuditEntries",
            columns: new[] { "UserId", "At" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AuditEntries");
    }
}
