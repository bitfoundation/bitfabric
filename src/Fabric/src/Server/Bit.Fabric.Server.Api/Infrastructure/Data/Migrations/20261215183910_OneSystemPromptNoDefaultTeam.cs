using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.Fabric.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261215183910_OneSystemPromptNoDefaultTeam : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The Store team's prompt is the one every visitor already got, so it becomes the whole app's.
        migrationBuilder.Sql("""DELETE FROM "SystemPrompts" WHERE "TenantId" <> 'b1f71671-a1d6-4f97-abb9-d87d7b47d6e1'""");

        // Editing the prompt is a global admin's alone now, under another value, so no team's group keeps it.
        migrationBuilder.Sql("""DELETE FROM "RoleClaims" WHERE "ClaimType" = 'features' AND "ClaimValue" = '1.0'""");
        migrationBuilder.Sql("""DELETE FROM "UserClaims" WHERE "ClaimType" = 'features' AND "ClaimValue" = '1.0'""");

        // Every account got the Store team's members group when it was created; only the Store team's own members keep it.
        migrationBuilder.Sql("""
            DELETE FROM "UserRoles" WHERE "RoleId" = '9ff71672-a1d5-4f97-abb7-d87d6b47d5e8'
                AND NOT EXISTS (SELECT 1 FROM "TenantMemberships" WHERE "TenantMemberships"."TenantId" = 'b1f71671-a1d6-4f97-abb9-d87d7b47d6e1' AND "TenantMemberships"."UserId" = "UserRoles"."UserId")
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_PushNotificationSubscriptions_Tenants_TenantId",
            table: "PushNotificationSubscriptions");

        migrationBuilder.DropForeignKey(
            name: "FK_SystemPrompts_Tenants_TenantId",
            table: "SystemPrompts");

        migrationBuilder.DropIndex(
            name: "IX_SystemPrompts_TenantId_PromptKind",
            table: "SystemPrompts");

        migrationBuilder.DropIndex(
            name: "IX_PushNotificationSubscriptions_TenantId",
            table: "PushNotificationSubscriptions");

        migrationBuilder.DropColumn(
            name: "TenantId",
            table: "SystemPrompts");

        migrationBuilder.DropColumn(
            name: "TenantId",
            table: "PushNotificationSubscriptions");

        migrationBuilder.CreateIndex(
            name: "IX_SystemPrompts_PromptKind",
            table: "SystemPrompts",
            column: "PromptKind",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_SystemPrompts_PromptKind",
            table: "SystemPrompts");

        migrationBuilder.AddColumn<Guid>(
            name: "TenantId",
            table: "SystemPrompts",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<Guid>(
            name: "TenantId",
            table: "PushNotificationSubscriptions",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.UpdateData(
            table: "SystemPrompts",
            keyColumn: "Id",
            keyValue: new Guid("a8c94d94-0004-4dd0-921c-255e0a581424"),
            column: "TenantId",
            value: new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"));

        migrationBuilder.CreateIndex(
            name: "IX_SystemPrompts_TenantId_PromptKind",
            table: "SystemPrompts",
            columns: new[] { "TenantId", "PromptKind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PushNotificationSubscriptions_TenantId",
            table: "PushNotificationSubscriptions",
            column: "TenantId");

        migrationBuilder.AddForeignKey(
            name: "FK_PushNotificationSubscriptions_Tenants_TenantId",
            table: "PushNotificationSubscriptions",
            column: "TenantId",
            principalTable: "Tenants",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_SystemPrompts_Tenants_TenantId",
            table: "SystemPrompts",
            column: "TenantId",
            principalTable: "Tenants",
            principalColumn: "Id");
    }
}
