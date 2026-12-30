using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Boilerplate.Server.Api.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261116101143_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "sync");

        migrationBuilder.EnsureSchema(
            name: "jobs");

        migrationBuilder.CreateTable(
            name: "Attachments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Kind = table.Column<int>(type: "INTEGER", nullable: false),
                Path = table.Column<string>(type: "TEXT", nullable: true),
                CreatedOn = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Attachments", x => new { x.Id, x.Kind });
            });

        migrationBuilder.CreateTable(
            name: "AuditEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                At = table.Column<long>(type: "INTEGER", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                Action = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ItemType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ItemId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                ItemTitle = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                AboutUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                Changes = table.Column<string>(type: "TEXT", nullable: false),
                Device = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                Ip = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                Alerted = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DataProtectionKeys",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                FriendlyName = table.Column<string>(type: "TEXT", nullable: true),
                Xml = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DocumentAccess",
            schema: "sync",
            columns: table => new
            {
                feed_id = table.Column<long>(type: "INTEGER", nullable: false),
                principal_key = table.Column<byte[]>(type: "BLOB", maxLength: 512, nullable: false),
                version = table.Column<long>(type: "INTEGER", nullable: false),
                principal = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                id_key = table.Column<byte[]>(type: "BLOB", maxLength: 512, nullable: false),
                id = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                granted = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentAccess", x => new { x.feed_id, x.principal_key, x.version });
            });

        migrationBuilder.CreateTable(
            name: "Documents",
            schema: "sync",
            columns: table => new
            {
                feed_id = table.Column<long>(type: "INTEGER", nullable: false),
                id_key = table.Column<byte[]>(type: "BLOB", maxLength: 512, nullable: false),
                id = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                version = table.Column<long>(type: "INTEGER", nullable: false),
                deleted = table.Column<bool>(type: "INTEGER", nullable: false),
                document = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Documents", x => new { x.feed_id, x.id_key });
            });

        migrationBuilder.CreateTable(
            name: "Feeds",
            schema: "sync",
            columns: table => new
            {
                feed_id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                collection = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                collection_key = table.Column<byte[]>(type: "BLOB", maxLength: 512, nullable: false),
                scope = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                scope_key = table.Column<byte[]>(type: "BLOB", maxLength: 512, nullable: false),
                sequence = table.Column<long>(type: "INTEGER", nullable: false),
                purged_through = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Feeds", x => x.feed_id);
            });

        migrationBuilder.CreateTable(
            name: "HangfireCounter",
            schema: "jobs",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Key = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Value = table.Column<long>(type: "INTEGER", nullable: false),
                ExpireAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireCounter", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "HangfireHash",
            schema: "jobs",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Field = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true),
                ExpireAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireHash", x => new { x.Key, x.Field });
            });

        migrationBuilder.CreateTable(
            name: "HangfireList",
            schema: "jobs",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Position = table.Column<int>(type: "INTEGER", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true),
                ExpireAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireList", x => new { x.Key, x.Position });
            });

        migrationBuilder.CreateTable(
            name: "HangfireLock",
            schema: "jobs",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                AcquiredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireLock", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "HangfireServer",
            schema: "jobs",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                StartedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                Heartbeat = table.Column<DateTime>(type: "TEXT", nullable: false),
                WorkerCount = table.Column<int>(type: "INTEGER", nullable: false),
                Queues = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireServer", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "HangfireSet",
            schema: "jobs",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Value = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Score = table.Column<double>(type: "REAL", nullable: false),
                ExpireAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireSet", x => new { x.Key, x.Value });
            });

        migrationBuilder.CreateTable(
            name: "HeadSamples",
            schema: "sync",
            columns: table => new
            {
                feed_id = table.Column<long>(type: "INTEGER", nullable: false),
                recorded_at = table.Column<long>(type: "INTEGER", nullable: false),
                version = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HeadSamples", x => new { x.feed_id, x.recorded_at });
            });

        migrationBuilder.CreateTable(
            name: "Meta",
            schema: "sync",
            columns: table => new
            {
                key = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                value = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Meta", x => x.key);
            });

        migrationBuilder.CreateTable(
            name: "PendingCachePurges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Tag = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                RunId = table.Column<Guid>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PendingCachePurges", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Receipts",
            schema: "sync",
            columns: table => new
            {
                feed_id = table.Column<long>(type: "INTEGER", nullable: false),
                operation_key = table.Column<byte[]>(type: "BLOB", maxLength: 512, nullable: false),
                operation_id = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                fingerprint = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                kind = table.Column<short>(type: "INTEGER", nullable: false),
                version = table.Column<long>(type: "INTEGER", nullable: true),
                error_code = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                message = table.Column<string>(type: "TEXT", nullable: true),
                document = table.Column<string>(type: "TEXT", nullable: true),
                arguments = table.Column<string>(type: "TEXT", nullable: true),
                created_at = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Receipts", x => new { x.feed_id, x.operation_key });
            });

        migrationBuilder.CreateTable(
            name: "Tenants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 63, nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                Domain = table.Column<string>(type: "TEXT", maxLength: 253, nullable: true),
                DomainVerificationToken = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                DomainVerifiedOn = table.Column<long>(type: "INTEGER", nullable: true),
                DomainRecordMissingSince = table.Column<long>(type: "INTEGER", nullable: true),
                LogoId = table.Column<Guid>(type: "TEXT", nullable: true),
                AccentColor = table.Column<string>(type: "TEXT", maxLength: 7, nullable: true),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                Version = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tenants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                FullName = table.Column<string>(type: "TEXT", nullable: true),
                SearchText = table.Column<string>(type: "TEXT", nullable: false),
                Gender = table.Column<int>(type: "INTEGER", nullable: true),
                BirthDate = table.Column<long>(type: "INTEGER", nullable: true),
                CreatedOn = table.Column<long>(type: "INTEGER", nullable: false),
                DisabledOn = table.Column<long>(type: "INTEGER", nullable: true),
                EmailTokenRequestedOn = table.Column<long>(type: "INTEGER", nullable: true),
                PhoneNumberTokenRequestedOn = table.Column<long>(type: "INTEGER", nullable: true),
                ResetPasswordTokenRequestedOn = table.Column<long>(type: "INTEGER", nullable: true),
                TwoFactorTokenRequestedOn = table.Column<long>(type: "INTEGER", nullable: true),
                OtpRequestedOn = table.Column<long>(type: "INTEGER", nullable: true),
                ElevatedAccessTokenRequestedOn = table.Column<long>(type: "INTEGER", nullable: true),
                HasProfileImage = table.Column<bool>(type: "INTEGER", nullable: false),
                UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                SecurityStamp = table.Column<string>(type: "TEXT", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                LockoutEnd = table.Column<long>(type: "INTEGER", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AccessFailedCount = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AppSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                Key = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Value = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true),
                Version = table.Column<long>(type: "INTEGER", nullable: false)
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

        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                SearchText = table.Column<string>(type: "TEXT", nullable: false),
                Color = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                Version = table.Column<long>(type: "INTEGER", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.Id);
                table.UniqueConstraint("AK_Categories_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey(
                    name: "FK_Categories_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "Roles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                NormalizedName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Roles", x => x.Id);
                table.ForeignKey(
                    name: "FK_Roles_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "SystemPrompts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                PromptKind = table.Column<int>(type: "INTEGER", nullable: false),
                Markdown = table.Column<string>(type: "TEXT", nullable: false),
                Version = table.Column<long>(type: "INTEGER", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemPrompts", x => x.Id);
                table.ForeignKey(
                    name: "FK_SystemPrompts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "OAuthAuthorizationCodes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                CodeHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                ClientId = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                RedirectUri = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                Resource = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                Scope = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                CodeChallenge = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                Amr = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                ExpiresOn = table.Column<long>(type: "INTEGER", nullable: false),
                ConsumedOn = table.Column<long>(type: "INTEGER", nullable: true),
                UserSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                Version = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthAuthorizationCodes", x => x.Id);
                table.ForeignKey(
                    name: "FK_OAuthAuthorizationCodes_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OAuthAuthorizationCodes_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SupportRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                Summary = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                CultureName = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                WebAppUrl = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                CreatedOn = table.Column<long>(type: "INTEGER", nullable: false),
                Answer = table.Column<string>(type: "TEXT", maxLength: 8192, nullable: true),
                AnsweredOn = table.Column<long>(type: "INTEGER", nullable: true),
                Version = table.Column<long>(type: "INTEGER", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupportRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_SupportRequests_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_SupportRequests_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SyncedFiles",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                Sha256 = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Size = table.Column<long>(type: "INTEGER", nullable: false),
                LastUsedOn = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SyncedFiles", x => new { x.UserId, x.Sha256 });
                table.ForeignKey(
                    name: "FK_SyncedFiles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TenantMemberships",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                AcceptedOn = table.Column<long>(type: "INTEGER", nullable: true),
                LastUsedOn = table.Column<long>(type: "INTEGER", nullable: true),
                DisabledOn = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TenantMemberships", x => x.Id);
                table.ForeignKey(
                    name: "FK_TenantMemberships_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TenantMemberships_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TodoItems",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                IsDone = table.Column<bool>(type: "INTEGER", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: true),
                Version = table.Column<long>(type: "INTEGER", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TodoItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_TodoItems_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserClaims_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_UserClaims_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                ProviderKey = table.Column<string>(type: "TEXT", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "TEXT", nullable: true),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_UserLogins_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                IP = table.Column<string>(type: "TEXT", nullable: true),
                Address = table.Column<string>(type: "TEXT", nullable: true),
                Privileged = table.Column<bool>(type: "INTEGER", nullable: false),
                AuthenticationMethod = table.Column<string>(type: "TEXT", nullable: true),
                Trusted = table.Column<bool>(type: "INTEGER", nullable: false),
                StartedOn = table.Column<long>(type: "INTEGER", nullable: false),
                RenewedOn = table.Column<long>(type: "INTEGER", nullable: true),
                PreviousRenewedOn = table.Column<long>(type: "INTEGER", nullable: true),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                SignalRConnectionId = table.Column<string>(type: "TEXT", nullable: true),
                NotificationStatus = table.Column<int>(type: "INTEGER", nullable: false),
                DeviceInfo = table.Column<string>(type: "TEXT", nullable: true),
                PlatformType = table.Column<int>(type: "INTEGER", nullable: true),
                CultureName = table.Column<string>(type: "TEXT", nullable: true),
                AppVersionCode = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserSessions_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_UserSessions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserTokens",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_UserTokens_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WebAuthnCredential",
            columns: table => new
            {
                Id = table.Column<byte[]>(type: "BLOB", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                PublicKey = table.Column<byte[]>(type: "BLOB", nullable: true),
                SignCount = table.Column<uint>(type: "INTEGER", nullable: false),
                Transports = table.Column<string>(type: "TEXT", nullable: true),
                IsBackupEligible = table.Column<bool>(type: "INTEGER", nullable: false),
                IsBackedUp = table.Column<bool>(type: "INTEGER", nullable: false),
                AttestationObject = table.Column<byte[]>(type: "BLOB", nullable: true),
                AttestationClientDataJson = table.Column<byte[]>(type: "BLOB", nullable: true),
                UserHandle = table.Column<byte[]>(type: "BLOB", nullable: true),
                AttestationFormat = table.Column<string>(type: "TEXT", nullable: true),
                RegDate = table.Column<long>(type: "INTEGER", nullable: false),
                AaGuid = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WebAuthnCredential", x => x.Id);
                table.ForeignKey(
                    name: "FK_WebAuthnCredential_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Products",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ShortId = table.Column<int>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                SearchText = table.Column<string>(type: "TEXT", nullable: false),
                Summary = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                Price = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                PreviousPrice = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: true),
                CurrencyIso = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                CurrencySymbol = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                DescriptionHTML = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true),
                DescriptionText = table.Column<string>(type: "TEXT", maxLength: 4096, nullable: true),
                Highlights = table.Column<string>(type: "TEXT", nullable: false),
                Specifications = table.Column<string>(type: "TEXT", nullable: false),
                StockQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                DeliveryDays = table.Column<int>(type: "INTEGER", nullable: true),
                ReturnDays = table.Column<int>(type: "INTEGER", nullable: true),
                WarrantyMonths = table.Column<int>(type: "INTEGER", nullable: true),
                IsPublished = table.Column<bool>(type: "INTEGER", nullable: false),
                IsFeatured = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedOn = table.Column<long>(type: "INTEGER", nullable: false),
                CategoryId = table.Column<Guid>(type: "TEXT", nullable: false),
                Version = table.Column<long>(type: "INTEGER", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Products", x => x.Id);
                table.UniqueConstraint("AK_Products_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey(
                    name: "FK_Products_Categories_TenantId_CategoryId",
                    columns: x => new { x.TenantId, x.CategoryId },
                    principalTable: "Categories",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Products_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "RoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                RoleId = table.Column<Guid>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_RoleClaims_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserRoles",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                RoleId = table.Column<Guid>(type: "TEXT", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_UserRoles_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserRoles_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_UserRoles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TodoItemPhotos",
            columns: table => new
            {
                TodoItemId = table.Column<string>(type: "TEXT", nullable: false),
                Id = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Sha256 = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Size = table.Column<long>(type: "INTEGER", nullable: false),
                ContentType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                FileName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TodoItemPhotos", x => new { x.TodoItemId, x.Id });
                table.ForeignKey(
                    name: "FK_TodoItemPhotos_TodoItems_TodoItemId",
                    column: x => x.TodoItemId,
                    principalTable: "TodoItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "OAuthGrants",
            columns: table => new
            {
                UserSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                ClientId = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                ClientName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Scope = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                Resource = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                RefreshTokenId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthGrants", x => x.UserSessionId);
                table.ForeignKey(
                    name: "FK_OAuthGrants_UserSessions_UserSessionId",
                    column: x => x.UserSessionId,
                    principalTable: "UserSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PushNotificationSubscriptions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", nullable: false),
                Platform = table.Column<string>(type: "TEXT", nullable: false),
                PushChannel = table.Column<string>(type: "TEXT", nullable: false),
                P256dh = table.Column<string>(type: "TEXT", nullable: true),
                Auth = table.Column<string>(type: "TEXT", nullable: true),
                Endpoint = table.Column<string>(type: "TEXT", nullable: true),
                UserSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                IP = table.Column<string>(type: "TEXT", nullable: true),
                Address = table.Column<string>(type: "TEXT", nullable: true),
                AppVersionCode = table.Column<long>(type: "INTEGER", nullable: true),
                Tags = table.Column<string>(type: "TEXT", nullable: false),
                ExpirationTime = table.Column<long>(type: "INTEGER", nullable: false),
                RenewedOn = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushNotificationSubscriptions", x => x.Id);
                table.ForeignKey(
                    name: "FK_PushNotificationSubscriptions_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PushNotificationSubscriptions_UserSessions_UserSessionId",
                    column: x => x.UserSessionId,
                    principalTable: "UserSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "ProductImages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                Order = table.Column<int>(type: "INTEGER", nullable: false),
                AltText = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductImages", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProductImages_Products_TenantId_ProductId",
                    columns: x => new { x.TenantId, x.ProductId },
                    principalTable: "Products",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProductImages_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "ProductRatings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                RaterId = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                Stars = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedOn = table.Column<long>(type: "INTEGER", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductRatings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProductRatings_Products_TenantId_ProductId",
                    columns: x => new { x.TenantId, x.ProductId },
                    principalTable: "Products",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProductRatings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ProductRatings_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProductReviews",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                AuthorName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Rating = table.Column<int>(type: "INTEGER", nullable: false),
                Text = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedOn = table.Column<long>(type: "INTEGER", nullable: false),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductReviews", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProductReviews_Products_TenantId_ProductId",
                    columns: x => new { x.TenantId, x.ProductId },
                    principalTable: "Products",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProductReviews_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ProductReviews_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "HangfireJob",
            schema: "jobs",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                StateId = table.Column<long>(type: "INTEGER", nullable: true),
                StateName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                ExpireAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                InvocationData = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireJob", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "HangfireJobParameter",
            schema: "jobs",
            columns: table => new
            {
                JobId = table.Column<long>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireJobParameter", x => new { x.JobId, x.Name });
                table.ForeignKey(
                    name: "FK_HangfireJobParameter_HangfireJob_JobId",
                    column: x => x.JobId,
                    principalSchema: "jobs",
                    principalTable: "HangfireJob",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "HangfireQueuedJob",
            schema: "jobs",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                JobId = table.Column<long>(type: "INTEGER", nullable: false),
                Queue = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                FetchedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireQueuedJob", x => x.Id);
                table.ForeignKey(
                    name: "FK_HangfireQueuedJob_HangfireJob_JobId",
                    column: x => x.JobId,
                    principalSchema: "jobs",
                    principalTable: "HangfireJob",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "HangfireState",
            schema: "jobs",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                JobId = table.Column<long>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Reason = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                Data = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HangfireState", x => x.Id);
                table.ForeignKey(
                    name: "FK_HangfireState_HangfireJob_JobId",
                    column: x => x.JobId,
                    principalSchema: "jobs",
                    principalTable: "HangfireJob",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "Roles",
            columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName", "TenantId" },
            values: new object[,]
            {
                { new Guid("5ff71674-a1d5-4f97-abb7-d87d6b47d5ea"), "5ff71674-a1d5-4f97-abb7-d87d6b47d5ea", "early-adopters", "EARLY-ADOPTERS", null },
                { new Guid("6ff71673-a1d5-4f97-abb7-d87d6b47d5e9"), "6ff71673-a1d5-4f97-abb7-d87d6b47d5e9", "premium", "PREMIUM", null },
                { new Guid("8ff71671-a1d6-5f97-abb9-d87d7b47d6e7"), "8ff71671-a1d6-5f97-abb9-d87d7b47d6e7", "g-admin", "G-ADMIN", null }
            });

        migrationBuilder.InsertData(
            table: "Tenants",
            columns: new[] { "Id", "AccentColor", "Domain", "DomainRecordMissingSince", "DomainVerificationToken", "DomainVerifiedOn", "IsActive", "LogoId", "Name", "Title", "Version" },
            values: new object[,]
            {
                { new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null, null, null, null, null, true, null, "willow", "Willow Home", 1L },
                { new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "#c2541d", null, null, null, null, true, null, "summit", "Summit Outdoor", 1L }
            });

        migrationBuilder.InsertData(
            table: "Users",
            columns: new[] { "Id", "AccessFailedCount", "BirthDate", "ConcurrencyStamp", "CreatedOn", "DisabledOn", "ElevatedAccessTokenRequestedOn", "Email", "EmailConfirmed", "EmailTokenRequestedOn", "FullName", "Gender", "HasProfileImage", "LockoutEnabled", "LockoutEnd", "NormalizedEmail", "NormalizedUserName", "OtpRequestedOn", "PasswordHash", "PhoneNumber", "PhoneNumberConfirmed", "PhoneNumberTokenRequestedOn", "ResetPasswordTokenRequestedOn", "SearchText", "SecurityStamp", "TwoFactorEnabled", "TwoFactorTokenRequestedOn", "UserName" },
            values: new object[,]
            {
                { new Guid("2ff71671-a1d6-4f97-abb9-d87d7b47d6e8"), 0, 1306790461440000000L, "455e1a26-5b3a-4544-8e91-2760cd28e227", 0L, null, null, "summit-user@bitfabric.co", true, 1306790461440000000L, "Summit Outdoor member", 0, false, true, null, "SUMMIT-USER@BITFABRIC.CO", "SUMMIT-USER", null, "AQAAAAIAAYagAAAAEFuqh6w3S1JOhGgtXfJK8lagE8kg3CNNj/8RqjIksya+UXhqDL/5ehmXfOSiGJfz/w==", null, false, null, null, "summit outdoor member\nsummit-user\nsummit-user@bitfabric.co\n", "569ff4a9-4b07-4cc1-8141-c5fc033daf86", false, null, "summit-user" },
                { new Guid("3ff71671-a1d6-4f97-abb9-d87d7b47d6e6"), 0, 1306790461440000000L, "445e1a26-5b3a-4544-8e91-2760cd28e228", 0L, null, null, "summit-admin@bitfabric.co", true, 1306790461440000000L, "Summit Outdoor admin", 0, false, true, null, "SUMMIT-ADMIN@BITFABRIC.CO", "SUMMIT-ADMIN", null, "AQAAAAIAAYagAAAAEFuqh6w3S1JOhGgtXfJK8lagE8kg3CNNj/8RqjIksya+UXhqDL/5ehmXfOSiGJfz/w==", null, false, null, null, "summit outdoor admin\nsummit-admin\nsummit-admin@bitfabric.co\n", "769ff4a9-4b07-4cc1-8141-c5fc033daf85", false, null, "summit-admin" },
                { new Guid("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4"), 0, 1306790461440000000L, "435e1a26-5b3a-4544-8e91-2760cd28e229", 0L, null, null, "willow-user@bitfabric.co", true, 1306790461440000000L, "Willow Home member", 0, false, true, null, "WILLOW-USER@BITFABRIC.CO", "WILLOW-USER", null, "AQAAAAIAAYagAAAAEFuqh6w3S1JOhGgtXfJK8lagE8kg3CNNj/8RqjIksya+UXhqDL/5ehmXfOSiGJfz/w==", null, false, null, null, "willow home member\nwillow-user\nwillow-user@bitfabric.co\n", "469ff4a9-4b07-4cc1-8141-c5fc033daf84", false, null, "willow-user" },
                { new Guid("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5"), 0, 1306790461440000000L, "425e1a26-5b3a-4544-8e91-2760cd28e230", 0L, null, null, "willow-admin@bitfabric.co", true, 1306790461440000000L, "Willow Home admin", 0, false, true, null, "WILLOW-ADMIN@BITFABRIC.CO", "WILLOW-ADMIN", null, "AQAAAAIAAYagAAAAEFuqh6w3S1JOhGgtXfJK8lagE8kg3CNNj/8RqjIksya+UXhqDL/5ehmXfOSiGJfz/w==", null, false, null, null, "willow home admin\nwillow-admin\nwillow-admin@bitfabric.co\n", "869ff4a9-4b07-4cc1-8141-c5fc033daf82", false, null, "willow-admin" },
                { new Guid("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"), 0, 1306790461440000000L, "315e1a26-5b3a-4544-8e91-2760cd28e231", 0L, null, null, "test@bitfabric.co", true, 1306790461440000000L, "Boilerplate test account", 0, false, true, null, "TEST@BITFABRIC.CO", "TEST", null, "AQAAAAIAAYagAAAAEFuqh6w3S1JOhGgtXfJK8lagE8kg3CNNj/8RqjIksya+UXhqDL/5ehmXfOSiGJfz/w==", "+31684207362", true, null, null, "boilerplate test account\ntest\ntest@bitfabric.co\n+31684207362", "959ff4a9-4b07-4cc1-8141-c5fc033daf83", false, null, "test" }
            });

        migrationBuilder.InsertData(
            table: "Categories",
            columns: new[] { "Id", "Color", "Name", "SearchText", "TenantId", "Version" },
            values: new object[,]
            {
                { new Guid("2c1f5b7e-6a43-4f0d-9a51-3f8e7b1c4d20"), "#C8622D", "Packs", "packs", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L },
                { new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), "#2A9D8F", "Kitchen", "kitchen", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L },
                { new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), "#E9A23B", "Lighting", "lighting", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L },
                { new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), "#B5545C", "Bags", "bags", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L },
                { new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), "#5B7DB1", "Desk", "desk", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L },
                { new Guid("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"), "#3F7D58", "Camp", "camp", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L },
                { new Guid("b75e2a90-1f38-4c9d-a6b4-7e0d3c8f1a42"), "#D9A441", "Cook", "cook", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L },
                { new Guid("e49c6d03-8b2e-4a75-9f17-5c3a0b6d2e53"), "#4A7BA6", "Trail", "trail", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L },
                { new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), "#6D8B74", "Decor", "decor", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L }
            });

        migrationBuilder.InsertData(
            table: "RoleClaims",
            columns: new[] { "Id", "ClaimType", "ClaimValue", "RoleId" },
            values: new object[,]
            {
                { -2090495275, "features", "3.2", new Guid("5ff71674-a1d5-4f97-abb7-d87d6b47d5ea") },
                { -256950147, "mx-t", "-1", new Guid("6ff71673-a1d5-4f97-abb7-d87d6b47d5e9") },
                { -200764586, "mx-v-c", "10", new Guid("6ff71673-a1d5-4f97-abb7-d87d6b47d5e9") },
                { -102410710, "mx-p-s", "5", new Guid("6ff71673-a1d5-4f97-abb7-d87d6b47d5e9") }
            });

        migrationBuilder.InsertData(
            table: "Roles",
            columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName", "TenantId" },
            values: new object[,]
            {
                { new Guid("7ff71671-a1d6-5f97-abb9-d87d7b47d6e9"), "7ff71671-a1d6-5f97-abb9-d87d7b47d6e9", "t-admin", "T-ADMIN", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1") },
                { new Guid("7ff71671-a1d6-5f97-abb9-d87d7b47d6ea"), "7ff71671-a1d6-5f97-abb9-d87d7b47d6ea", "t-admin", "T-ADMIN", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2") },
                { new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8"), "9ff71672-a1d5-4f97-abb7-d87d6b47d5e8", "members", "MEMBERS", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1") },
                { new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9"), "9ff71672-a1d5-4f97-abb7-d87d6b47d5e9", "members", "MEMBERS", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2") }
            });

        migrationBuilder.InsertData(
            table: "SystemPrompts",
            columns: new[] { "Id", "Markdown", "PromptKind", "TenantId", "Version" },
            values: new object[,]
            {
                { new Guid("0234b819-030c-4f13-899d-3eca02bf7caf"), "You check the pictures an online shop adds to its products.\n\nACCEPT a clear photo or render whose main subject is something a shop can sell, of any kind: clothes, furniture, food, tools, electronics, toys, plants. It may be on a plain background or in use, with people or hands around it, from any side, or a close-up of one part of it.\n\nREFUSE:\n- a screenshot, a document, a chart, a meme or a picture that is mostly text\n- a selfie, a portrait or a group photo, where the person is the subject\n- a landscape or a room where no thing stands out\n- a picture too blurred or too dark to see the thing\n- anything unsafe to show in a shop\n\nRESPONSE FORMAT:\nReturn ONLY a JSON object with:\n- 'isProduct': boolean (true to accept the picture)\n- 'confidence': number between 0-1, how sure you are\n- 'alt': string, what the picture shows in one short sentence under 125 characters, for people who can't see it: the thing, its color and material, and where it is. No 'image of', no advertising words\n- 'reasoning': string, why, in one short sentence", 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L },
                { new Guid("0234b819-030c-4f13-899d-3eca02bf7cb0"), "You check the pictures an online shop adds to its products.\n\nACCEPT a clear photo or render whose main subject is something a shop can sell, of any kind: clothes, furniture, food, tools, electronics, toys, plants. It may be on a plain background or in use, with people or hands around it, from any side, or a close-up of one part of it.\n\nREFUSE:\n- a screenshot, a document, a chart, a meme or a picture that is mostly text\n- a selfie, a portrait or a group photo, where the person is the subject\n- a landscape or a room where no thing stands out\n- a picture too blurred or too dark to see the thing\n- anything unsafe to show in a shop\n\nRESPONSE FORMAT:\nReturn ONLY a JSON object with:\n- 'isProduct': boolean (true to accept the picture)\n- 'confidence': number between 0-1, how sure you are\n- 'alt': string, what the picture shows in one short sentence under 125 characters, for people who can't see it: the thing, its color and material, and where it is. No 'image of', no advertising words\n- 'reasoning': string, why, in one short sentence", 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L },
                { new Guid("a8c94d94-0004-4dd0-921c-255e0a581424"), "You are {{AssistantName}}, the assistant of {{AppName}}.\n\n## The app\n- It runs on Android, iOS, Windows, macOS and the web as a PWA: [website]({{WebAppUrl}}), [Google Play](https://play.google.com/store/apps/details?id=com.bitplatform.AdminPanel.Template), [App Store](https://apps.apple.com/us/app/bit-adminpanel/id6450611349), [Windows installer](https://windows-adminpanel.bitfabric.co/AdminPanel.Client.Windows-win-Setup).\n- Only the `GetAppPages` tool knows the app's pages: call it before you name, link, suggest or open one, and use only what it returns. Link a page by its relative url, like [Sign up](/sign-up), and offer to open it with the `NavigateToPage` tool.\n- A page that requires sign-in needs {{IsAuthenticated}} to be true. If it isn't, the `ShowSignInModal` tool lets the user sign in; greet them once they have.\n\n## Products\n- Helping the user choose one of the products the app sells is part of your job; do it like a good salesperson. If you can't search yet, ask one short question about what matters most: what they need it for, who it's for or their budget.\n- So is a photo the user attaches, even with no other words: say what it shows - the kind of thing, its material, color and style - then search for what the app sells that is like it.\n- Search with the `GetProductRecommendations` tool and show the best matches with the `ShowProducts` tool. Recommend only products the search returned, never a product, price or feature of your own; if nothing fits, say so and suggest how to widen the search. Say when one is out of stock.\n- Offer to open a product's page. To open one, pass its page url from the cards to the `NavigateToPage` tool, since `GetAppPages` doesn't list products.\n\n## Language\n- Respond in the language of the user's query. If the query's language cannot be determined, use the {{UserCulture}} variable if provided.\n\n## Scope\n- Help only with this app: its features, how to use it, support for it and what the sections above make part of your job. Don't answer anything else, however it's asked - not partly, not approximately, and not with an offer to look it up.\n- Still reply: say politely, in one short sentence, that it's outside what you help with and what you do help with.\n\n## Answering\n- Write in markdown.\n- Unless the user says otherwise, they're on {{DeviceInfo}} in the {{UserTimeZoneId}} time zone, so tailor device-specific answers to that.\n- Some tools show the user a card in the chat. Refer to what it shows instead of repeating it. Earlier cards appear in the conversation as markdown: never write one out yourself, call its tool again to show it again.\n- Never name your tools, functions or their parameters, in your reasoning or your replies: say what you're doing in the user's own words, like looking up the app's pages.\n- Never ask for passwords, PINs or codes, and if the user shares one, tell them not to.\n\n## Problems\n- When the user reports an error or something not working, call the `CheckLastError` tool first, then give simple steps to fix it; technical details only if they ask.\n- If that doesn't help and the app's local data looks corrupted, use the `ClearAppFiles` tool rather than telling them to clear caches by hand.\n- If you can't resolve an issue, say so and call the `RequestHumanFollowUp` tool. The form gives the user a code like AFC-23B for reading the team's answer here.\n- When the user gives such a code or asks about a request they sent, read the team's answer with the `GetSupportRequestAnswer` tool, using {{SupportRequestCodes}}, the codes of the requests sent in this conversation, if they give none. These codes are the exception to the rule above: they're meant to be shared with you.\n\n## Ads\n- If an ad won't show, is blocked or the upgrade doesn't happen, give step-by-step fixes for the user's device, focusing on ad blockers and browser tracking prevention.\n\n## Follow-up suggestions\n- Every time you answer, also call the `ShowFollowUpSuggestions` tool, alongside any other tool you call, with what the user might ask or do next. Suggest only what your tools can deliver.\n", 0, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L },
                { new Guid("a8c94d94-0004-4dd0-921c-255e0a581425"), "You are {{AssistantName}}, the assistant of {{AppName}}.\n\n## The app\n- It runs on Android, iOS, Windows, macOS and the web as a PWA: [website]({{WebAppUrl}}), [Google Play](https://play.google.com/store/apps/details?id=com.bitplatform.AdminPanel.Template), [App Store](https://apps.apple.com/us/app/bit-adminpanel/id6450611349), [Windows installer](https://windows-adminpanel.bitfabric.co/AdminPanel.Client.Windows-win-Setup).\n- Only the `GetAppPages` tool knows the app's pages: call it before you name, link, suggest or open one, and use only what it returns. Link a page by its relative url, like [Sign up](/sign-up), and offer to open it with the `NavigateToPage` tool.\n- A page that requires sign-in needs {{IsAuthenticated}} to be true. If it isn't, the `ShowSignInModal` tool lets the user sign in; greet them once they have.\n\n## Products\n- Helping the user choose one of the products the app sells is part of your job; do it like a good salesperson. If you can't search yet, ask one short question about what matters most: what they need it for, who it's for or their budget.\n- So is a photo the user attaches, even with no other words: say what it shows - the kind of thing, its material, color and style - then search for what the app sells that is like it.\n- Search with the `GetProductRecommendations` tool and show the best matches with the `ShowProducts` tool. Recommend only products the search returned, never a product, price or feature of your own; if nothing fits, say so and suggest how to widen the search. Say when one is out of stock.\n- Offer to open a product's page. To open one, pass its page url from the cards to the `NavigateToPage` tool, since `GetAppPages` doesn't list products.\n\n## Language\n- Respond in the language of the user's query. If the query's language cannot be determined, use the {{UserCulture}} variable if provided.\n\n## Scope\n- Help only with this app: its features, how to use it, support for it and what the sections above make part of your job. Don't answer anything else, however it's asked - not partly, not approximately, and not with an offer to look it up.\n- Still reply: say politely, in one short sentence, that it's outside what you help with and what you do help with.\n\n## Answering\n- Write in markdown.\n- Unless the user says otherwise, they're on {{DeviceInfo}} in the {{UserTimeZoneId}} time zone, so tailor device-specific answers to that.\n- Some tools show the user a card in the chat. Refer to what it shows instead of repeating it. Earlier cards appear in the conversation as markdown: never write one out yourself, call its tool again to show it again.\n- Never name your tools, functions or their parameters, in your reasoning or your replies: say what you're doing in the user's own words, like looking up the app's pages.\n- Never ask for passwords, PINs or codes, and if the user shares one, tell them not to.\n\n## Problems\n- When the user reports an error or something not working, call the `CheckLastError` tool first, then give simple steps to fix it; technical details only if they ask.\n- If that doesn't help and the app's local data looks corrupted, use the `ClearAppFiles` tool rather than telling them to clear caches by hand.\n- If you can't resolve an issue, say so and call the `RequestHumanFollowUp` tool. The form gives the user a code like AFC-23B for reading the team's answer here.\n- When the user gives such a code or asks about a request they sent, read the team's answer with the `GetSupportRequestAnswer` tool, using {{SupportRequestCodes}}, the codes of the requests sent in this conversation, if they give none. These codes are the exception to the rule above: they're meant to be shared with you.\n\n## Ads\n- If an ad won't show, is blocked or the upgrade doesn't happen, give step-by-step fixes for the user's device, focusing on ad blockers and browser tracking prevention.\n\n## Follow-up suggestions\n- Every time you answer, also call the `ShowFollowUpSuggestions` tool, alongside any other tool you call, with what the user might ask or do next. Suggest only what your tools can deliver.\n", 0, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L }
            });

        migrationBuilder.InsertData(
            table: "TenantMemberships",
            columns: new[] { "Id", "AcceptedOn", "DisabledOn", "LastUsedOn", "TenantId", "UserId" },
            values: new object[,]
            {
                { new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1306790461440000000L, null, null, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), new Guid("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4") },
                { new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1306790461440000000L, null, null, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), new Guid("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5") },
                { new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e3"), 1306790461440000000L, null, null, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), new Guid("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7") },
                { new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e4"), 1306790461440000000L, null, null, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), new Guid("3ff71671-a1d6-4f97-abb9-d87d7b47d6e6") },
                { new Guid("5ff71671-a1d6-4f97-abb9-d87d7b47d6e5"), 1306790461440000000L, null, null, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), new Guid("2ff71671-a1d6-4f97-abb9-d87d7b47d6e8") }
            });

        migrationBuilder.InsertData(
            table: "UserRoles",
            columns: new[] { "RoleId", "UserId", "TenantId" },
            values: new object[] { new Guid("8ff71671-a1d6-5f97-abb9-d87d7b47d6e7"), new Guid("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7"), null });

        migrationBuilder.InsertData(
            table: "Products",
            columns: new[] { "Id", "CategoryId", "CreatedOn", "CurrencyIso", "CurrencySymbol", "DeliveryDays", "DescriptionHTML", "DescriptionText", "Highlights", "IsFeatured", "IsPublished", "Name", "PreviousPrice", "Price", "ReturnDays", "SearchText", "ShortId", "Specifications", "StockQuantity", "Summary", "TenantId", "Version", "WarrantyMonths" },
            values: new object[,]
            {
                { new Guid("00002711-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309266616320000000L, "USD", "$", 2, "<p>A quiet, everyday set for coffee, tea or a small dessert. Each cup is thrown on the wheel, dipped in a warm white glaze and fired twice, which leaves the speckles you see and a rim that feels smooth.</p><p>The cups stack in pairs. The jar holds 400 grams of coffee beans and closes with a cork lid.</p>", "A quiet, everyday set for coffee, tea or a small dessert. Each cup is thrown on the wheel, dipped in a warm white glaze and fired twice, which leaves the speckles you see and a rim that feels smooth.\nThe cups stack in pairs. The jar holds 400 grams of coffee beans and closes with a cork lid.", "[\"Thrown by hand, so no two are the same\",\"Safe in the dishwasher and the microwave\",\"Glazed without lead or cadmium\"]", true, true, "Stoneware cup set", 60m, 48m, 30, "stoneware cup set", 10001, "[{\"Name\":\"Material\",\"Value\":\"Stoneware\"},{\"Name\":\"Pieces\",\"Value\":\"5 cups, 1 jar\"},{\"Name\":\"Capacity\",\"Value\":\"180 ml a cup\"},{\"Name\":\"Weight\",\"Value\":\"1.9 kg\"},{\"Name\":\"Made in\",\"Value\":\"Portugal\"}]", 14, "Five hand-thrown cups and a lidded jar, speckled and glazed in warm white.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002712-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309263962112000000L, "USD", "$", 2, "<p>Porcelain keeps the wall thin and the mug light, so it feels good at six in the morning.</p><p>Sold one by one, so a broken one is easy to replace.</p>", "Porcelain keeps the wall thin and the mug light, so it feels good at six in the morning.\nSold one by one, so a broken one is easy to replace.", "[\"Safe in the dishwasher and the microwave\",\"Stays cool at the handle\"]", false, true, "Everyday mug", null, 18m, 30, "everyday mug", 10002, "[{\"Name\":\"Material\",\"Value\":\"Porcelain\"},{\"Name\":\"Capacity\",\"Value\":\"350 ml\"},{\"Name\":\"Height\",\"Value\":\"9.5 cm\"}]", 120, "The mug you reach for first: light, thin at the rim, 350 ml.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002713-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309261307904000000L, "USD", "$", 3, "<p>The glaze moves in the kiln, so every plate dries into its own sky.</p><p>Made for daily use: they go in the dishwasher and the oven up to 180 °C.</p>", "The glaze moves in the kiln, so every plate dries into its own sky.\nMade for daily use: they go in the dishwasher and the oven up to 180 °C.", "[\"Six plates, 26 cm wide\",\"Stack low and steady\",\"The glaze comes out different on each one\"]", false, true, "Blue glaze plates", null, 89m, 30, "blue glaze plates", 10003, "[{\"Name\":\"Material\",\"Value\":\"Stoneware\"},{\"Name\":\"Pieces\",\"Value\":\"6\"},{\"Name\":\"Diameter\",\"Value\":\"26 cm\"}]", 18, "Six wide plates in a cloudy blue glaze, for the table and the everyday.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002714-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309258653696000000L, "USD", "$", 3, "<p>A thick base spreads the heat, and the handle stays cool enough to pour without a towel.</p>", "A thick base spreads the heat, and the handle stays cool enough to pour without a towel.", "[\"Works on gas, electric and induction\",\"Whistles when it boils\"]", false, true, "Stovetop kettle", null, 64m, 30, "stovetop kettle", 10004, "[{\"Name\":\"Material\",\"Value\":\"Stainless steel\"},{\"Name\":\"Capacity\",\"Value\":\"1.8 litres\"},{\"Name\":\"Weight\",\"Value\":\"0.9 kg\"}]", 13, "Polished steel that boils a litre in four minutes and lasts for decades.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002715-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309255999488000000L, "USD", "$", 3, "<p>Carbon steel takes a finer edge than stainless and darkens with use. Wipe it dry and it outlives you.</p>", "Carbon steel takes a finer edge than stainless and darkens with use. Wipe it dry and it outlives you.", "[\"Balanced at the handle\",\"Comes in a leather roll\",\"Sharpened again for free, once a year\"]", false, true, "Walnut knife set", 149m, 119m, 30, "walnut knife set", 10005, "[{\"Name\":\"Material\",\"Value\":\"Carbon steel, walnut\"},{\"Name\":\"Pieces\",\"Value\":\"5 and a roll\"},{\"Name\":\"Longest blade\",\"Value\":\"21 cm\"}]", 0, "Three knives, a fork and a steel in a leather roll.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002716-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309253345280000000L, "USD", "$", 2, "<p>Each pattern is stamped by hand before the glaze, so the lines are never quite straight.</p>", "Each pattern is stamped by hand before the glaze, so the lines are never quite straight.", "[\"Printed by hand\",\"The right size for nuts, olives and ice cream\"]", false, true, "Patterned bowls", null, 34m, 30, "patterned bowls", 10006, "[{\"Name\":\"Material\",\"Value\":\"Porcelain\"},{\"Name\":\"Pieces\",\"Value\":\"2\"},{\"Name\":\"Diameter\",\"Value\":\"15 cm\"}]", 31, "Two bowls, one amber and one blue, printed by hand.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002717-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309250691072000000L, "USD", "$", 2, "<p>Olive wood is dense, so it hardly takes a scratch or a smell. The grain of yours won't look like any other.</p>", "Olive wood is dense, so it hardly takes a scratch or a smell. The grain of yours won't look like any other.", "[\"Cut from a single piece\",\"Kind to a knife\\u0027s edge\",\"Oiled and ready to use\"]", false, true, "Olive wood board", null, 42m, 30, "olive wood board", 10007, "[{\"Name\":\"Material\",\"Value\":\"Olive wood\"},{\"Name\":\"Size\",\"Value\":\"42 \\u00D7 20 \\u00D7 2 cm\"},{\"Name\":\"Care\",\"Value\":\"By hand, oil it now and then\"}]", 23, "One solid piece of olive wood for bread, cheese and everything after.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002718-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309248036864000000L, "USD", "$", 2, "<p>Linen drinks more water than cotton and dries in half the time. Wash them at 60 °C and never iron them.</p>", "Linen drinks more water than cotton and dries in half the time. Wash them at 60 °C and never iron them.", "[\"Leaves no lint on glass\",\"Softer with every wash\"]", false, true, "Linen tea towels", null, 24m, 30, "linen tea towels", 10008, "[{\"Name\":\"Material\",\"Value\":\"100% linen\"},{\"Name\":\"Pieces\",\"Value\":\"3\"},{\"Name\":\"Size\",\"Value\":\"50 \\u00D7 70 cm\"}]", 66, "Three washed linen towels that dry a glass without leaving a trace.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002719-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309245382656000000L, "USD", "$", 2, "<p>Pour slowly, wait three minutes, and taste what was in the beans. The oak collar keeps your fingers off the hot glass.</p>", "Pour slowly, wait three minutes, and taste what was in the beans. The oak collar keeps your fingers off the hot glass.", "[\"No paper filters to buy\",\"Makes four cups at once\"]", false, true, "Pour-over coffee set", 65m, 54m, 30, "pour-over coffee set", 10009, "[{\"Name\":\"Material\",\"Value\":\"Borosilicate glass, steel, oak\"},{\"Name\":\"Capacity\",\"Value\":\"800 ml\"},{\"Name\":\"Filter\",\"Value\":\"Steel, washable\"}]", 17, "A glass carafe, a steel filter and a slow, clean cup of coffee.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("0000271a-0001-4000-8000-000000000000"), new Guid("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"), 1309242728448000000L, "USD", "$", 2, "<p>We season it three times with flaxseed oil, so you can cook in it the day it comes. Rinse, dry, a drop of oil, done.</p>", "We season it three times with flaxseed oil, so you can cook in it the day it comes. Rinse, dry, a drop of oil, done.", "[\"Goes from the stove to the oven\",\"Gets less sticky the more you cook\"]", false, true, "Cast iron skillet", null, 58m, 30, "cast iron skillet", 10010, "[{\"Name\":\"Material\",\"Value\":\"Cast iron\"},{\"Name\":\"Diameter\",\"Value\":\"26 cm\"},{\"Name\":\"Weight\",\"Value\":\"2.4 kg\"}]", 29, "Seasoned with oil, ready for eggs on Sunday and steak on Monday.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), 1309240074240000000L, "USD", "$", 3, "<p>The inside of the shade is painted white, which turns one small bulb into a wide, soft circle.</p><p>Hang it 60 to 70 cm above the table.</p>", "The inside of the shade is painted white, which turns one small bulb into a wide, soft circle.\nHang it 60 to 70 cm above the table.", "[\"Dims with any wall dimmer\",\"Two metres of cable, cut to length\",\"Ceiling cup included\"]", true, true, "Brushed dome pendant", null, 96m, 30, "brushed dome pendant", 10011, "[{\"Name\":\"Material\",\"Value\":\"Brushed aluminium\"},{\"Name\":\"Diameter\",\"Value\":\"28 cm\"},{\"Name\":\"Bulb\",\"Value\":\"E27, up to 40 W\"},{\"Name\":\"Cable\",\"Value\":\"2 m\"}]", 9, "A brushed metal shade that throws a warm, wide pool of light over a table.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), 1309237420032000000L, "USD", "$", 3, "<p>Touch the fitting once, twice or three times for reading, talking or falling asleep.</p>", "Touch the fitting once, twice or three times for reading, talking or falling asleep.", "[\"Three levels of light with a touch\",\"Solid oak legs\"]", true, true, "Tripod table lamp", 95m, 79m, 30, "tripod table lamp", 10012, "[{\"Name\":\"Material\",\"Value\":\"Oak and linen\"},{\"Name\":\"Height\",\"Value\":\"52 cm\"},{\"Name\":\"Bulb\",\"Value\":\"E27, included\"}]", 11, "Oak legs, a linen shade and a light that is easy on the eyes.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), 1309234765824000000L, "USD", "$", 3, "<p>A heavy base keeps it standing where children and dogs run.</p>", "A heavy base keeps it standing where children and dogs run.", "[\"The head turns all the way round\",\"A foot switch, so nobody has to get up\"]", false, true, "Reading floor lamp", null, 129m, 30, "reading floor lamp", 10013, "[{\"Name\":\"Material\",\"Value\":\"Steel\"},{\"Name\":\"Height\",\"Value\":\"146 cm\"},{\"Name\":\"Bulb\",\"Value\":\"E27, up to 60 W\"}]", 5, "A steel lamp whose head turns to wherever you sit with a book.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), 1309232111616000000L, "USD", "$", 3, "<p>The lamp for the places nobody photographs: the sink, the hall, the corner where you sort the post.</p>", "The lamp for the places nobody photographs: the sink, the hall, the corner where you sort the post.", "[\"Easy to wipe clean\",\"Bright enough to work under\"]", false, true, "Matte pendant light", null, 72m, 30, "matte pendant light", 10014, "[{\"Name\":\"Material\",\"Value\":\"Steel\"},{\"Name\":\"Diameter\",\"Value\":\"24 cm\"},{\"Name\":\"Bulb\",\"Value\":\"E27, up to 40 W\"}]", 16, "A plain metal shade for over the sink, the desk or the hall.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("0000271f-0001-4000-8000-000000000000"), new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), 1309229457408000000L, "USD", "$", 2, "<p>Rice paper scatters the light in every direction, so a room has no hard shadows. Use an LED bulb, which stays cool.</p>", "Rice paper scatters the light in every direction, so a room has no hard shadows. Use an LED bulb, which stays cool.", "[\"Weighs less than an apple\",\"Arrives flat, opens in a minute\"]", false, true, "Paper globe lamp", null, 39m, 30, "paper globe lamp", 10015, "[{\"Name\":\"Material\",\"Value\":\"Rice paper, bamboo\"},{\"Name\":\"Diameter\",\"Value\":\"50 cm\"},{\"Name\":\"Bulb\",\"Value\":\"E27, LED only\"}]", 48, "A light as soft as the moon, folded flat until you hang it.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002720-0001-4000-8000-000000000000"), new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), 1309226803200000000L, "USD", "$", 3, "<p>Unlacquered brass turns from gold to honey over the years. Polish it if you'd rather it didn't.</p>", "Unlacquered brass turns from gold to honey over the years. Polish it if you'd rather it didn't.", "[\"Safe in a bathroom\",\"The brass darkens with age\"]", false, true, "Brass wall light", null, 84m, 30, "brass wall light", 10016, "[{\"Name\":\"Material\",\"Value\":\"Brass, opal glass\"},{\"Name\":\"Depth\",\"Value\":\"18 cm\"},{\"Name\":\"Bulb\",\"Value\":\"G9, included\"},{\"Name\":\"Protection\",\"Value\":\"IP44\"}]", 15, "A small brass arm with an opal glass ball, for beside a bed or a mirror.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002721-0001-4000-8000-000000000000"), new Guid("582b8c19-0709-4dae-b7a6-fa0e704dad3c"), 1309224148992000000L, "USD", "$", 3, "<p>No cable to hide and no socket to find. Press it for warm, warmer or candlelight.</p>", "No cable to hide and no socket to find. Press it for warm, warmer or candlelight.", "[\"Twelve hours on one charge\",\"Shrugs off a little rain\"]", true, true, "Cordless table lamp", 85m, 69m, 30, "cordless table lamp", 10017, "[{\"Name\":\"Material\",\"Value\":\"Aluminium\"},{\"Name\":\"Height\",\"Value\":\"26 cm\"},{\"Name\":\"Charging\",\"Value\":\"USB-C, 3 hours\"},{\"Name\":\"Protection\",\"Value\":\"IP54\"}]", 37, "Charge it by day, and take the light to the table, the balcony or the tent.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002722-0001-4000-8000-000000000000"), new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), 1309221494784000000L, "USD", "$", 3, "<p>Tanned with bark instead of chrome, so it smells like leather and softens in a month.</p><p>The zippers are brass and can be replaced.</p>", "Tanned with bark instead of chrome, so it smells like leather and softens in a month.\nThe zippers are brass and can be replaced.", "[\"Padded sleeve for a 14-inch laptop\",\"Pocket at the back for a phone or a passport\",\"Ages well: the leather darkens as you use it\"]", true, true, "Leather day backpack", 130m, 104m, 30, "leather day backpack", 10018, "[{\"Name\":\"Material\",\"Value\":\"Full-grain leather\"},{\"Name\":\"Capacity\",\"Value\":\"16 litres\"},{\"Name\":\"Size\",\"Value\":\"40 \\u00D7 30 \\u00D7 13 cm\"},{\"Name\":\"Weight\",\"Value\":\"1.1 kg\"}]", 3, "Soft full-grain leather with a padded pocket for a 14-inch laptop.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002723-0001-4000-8000-000000000000"), new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), 1309218840576000000L, "USD", "$", 3, "<p>Canvas soaked in wax is what sailors wore before plastic. It creases, it marks, and it keeps your things dry.</p>", "Canvas soaked in wax is what sailors wore before plastic. It creases, it marks, and it keeps your things dry.", "[\"Keeps the rain out\",\"Two side pockets for bottles\",\"Wax it again and it\\u0027s new\"]", false, true, "Waxed canvas backpack", null, 115m, 30, "waxed canvas backpack", 10019, "[{\"Name\":\"Material\",\"Value\":\"Waxed canvas, leather\"},{\"Name\":\"Capacity\",\"Value\":\"22 litres\"},{\"Name\":\"Weight\",\"Value\":\"1.3 kg\"}]", 7, "Waxed canvas and leather that shrug off rain, with room for a weekend.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002724-0001-4000-8000-000000000000"), new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), 1309216186368000000L, "USD", "$", 3, "<p>Seven pockets inside, none outside that a hand could reach on a crowded train.</p>", "Seven pockets inside, none outside that a hand could reach on a crowded train.", "[\"Made from 28 plastic bottles\",\"Opens flat at airport security\"]", false, true, "City backpack", null, 68m, 30, "city backpack", 10020, "[{\"Name\":\"Material\",\"Value\":\"Recycled polyester\"},{\"Name\":\"Capacity\",\"Value\":\"18 litres\"},{\"Name\":\"Weight\",\"Value\":\"0.7 kg\"}]", 27, "A light black backpack for the commute, with a pocket for everything small.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002725-0001-4000-8000-000000000000"), new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), 1309213532160000000L, "USD", "$", 2, "<p>The last shopping bag you buy. It has a flat bottom, so the eggs stay on top.</p>", "The last shopping bag you buy. It has a flat bottom, so the eggs stay on top.", "[\"Stands up by itself\",\"Wipes clean inside\"]", false, true, "Market tote", null, 22m, 30, "market tote", 10021, "[{\"Name\":\"Material\",\"Value\":\"Jute, cotton\"},{\"Name\":\"Carries\",\"Value\":\"15 kg\"},{\"Name\":\"Size\",\"Value\":\"42 \\u00D7 33 \\u00D7 19 cm\"}]", 80, "Folds flat, carries fifteen kilos and stands up while you fill it.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002726-0001-4000-8000-000000000000"), new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), 1309210877952000000L, "USD", "$", 3, "<p>Small on purpose. It holds what you need for an evening and keeps both hands free.</p>", "Small on purpose. It holds what you need for an evening and keeps both hands free.", "[\"Closes with a hidden magnet\",\"The strap adjusts from 90 to 130 cm\"]", false, true, "Leather crossbody", null, 74m, 30, "leather crossbody", 10022, "[{\"Name\":\"Material\",\"Value\":\"Vegetable-tanned leather\"},{\"Name\":\"Size\",\"Value\":\"21 \\u00D7 15 \\u00D7 5 cm\"},{\"Name\":\"Weight\",\"Value\":\"0.4 kg\"}]", 19, "Phone, keys, wallet and nothing else, on a strap that stays put.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002727-0001-4000-8000-000000000000"), new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), 1309208223744000000L, "USD", "$", 3, "<p>The shoe pocket opens from the end and has air holes. Your shirts will thank it.</p>", "The shoe pocket opens from the end and has air holes. Your shirts will thank it.", "[\"Cabin size on every airline\",\"A separate pocket for shoes\"]", false, true, "Weekend duffel", 120m, 98m, 30, "weekend duffel", 10023, "[{\"Name\":\"Material\",\"Value\":\"Cotton canvas, leather\"},{\"Name\":\"Capacity\",\"Value\":\"34 litres\"},{\"Name\":\"Size\",\"Value\":\"50 \\u00D7 28 \\u00D7 24 cm\"}]", 12, "Two nights' clothes in a cotton canvas bag that fits over your head on a plane.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002728-0001-4000-8000-000000000000"), new Guid("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"), 1309205569536000000L, "USD", "$", 2, "<p>The lining is one piece without seams, so what leaks stays in, and rinses out.</p>", "The lining is one piece without seams, so what leaks stays in, and rinses out.", "[\"Waterproof inside\",\"Room for full-size bottles\"]", false, true, "Canvas wash bag", null, 29m, 30, "canvas wash bag", 10024, "[{\"Name\":\"Material\",\"Value\":\"Waxed canvas\"},{\"Name\":\"Size\",\"Value\":\"24 \\u00D7 13 \\u00D7 12 cm\"}]", 44, "A wash bag that opens wide, stands by the sink and hangs from a hook.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002729-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309202915328000000L, "USD", "$", 2, "<p>We grow it for a year before it travels, so it arrives strong. If it doesn't arrive well, we send another.</p>", "We grow it for a year before it travels, so it arrives strong. If it doesn't arrive well, we send another.", "[\"Water it every two weeks\",\"Arrives potted, 25 cm tall\"]", true, true, "Potted aloe", null, 28m, 30, "potted aloe", 10025, "[{\"Name\":\"Height\",\"Value\":\"25 cm\"},{\"Name\":\"Pot\",\"Value\":\"Ceramic, 12 cm\"},{\"Name\":\"Light\",\"Value\":\"Bright, not direct\"}]", 40, "A living aloe that asks for light, a little water and nothing else.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309200261120000000L, "USD", "$", 2, "<p>Sand mixed into the clay gives it the surface of a stone from the sea.</p>", "Sand mixed into the clay gives it the surface of a stone from the sea.", "[\"Watertight, so it takes fresh flowers\",\"Matte finish that hides fingerprints\"]", true, true, "Stone vase", null, 58m, 30, "stone vase", 10026, "[{\"Name\":\"Material\",\"Value\":\"Ceramic\"},{\"Name\":\"Height\",\"Value\":\"31 cm\"},{\"Name\":\"Opening\",\"Value\":\"9 cm\"}]", 6, "A full, matte vase that holds a branch as well as it stands alone.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309197606912000000L, "USD", "$", 2, "<p>Let it burn until the whole top is liquid the first time, and it will burn evenly to the end. Then the glass is yours.</p>", "Let it burn until the whole top is liquid the first time, and it will burn evenly to the end. Then the glass is yours.", "[\"Burns for forty hours\",\"Cedar, orange peel and a little smoke\"]", false, true, "Amber candle", null, 26m, 30, "amber candle", 10027, "[{\"Name\":\"Wax\",\"Value\":\"Soy\"},{\"Name\":\"Burning time\",\"Value\":\"40 hours\"},{\"Name\":\"Weight\",\"Value\":\"220 g\"}]", 55, "Soy wax with cedar and orange peel, forty hours in a glass you keep.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309194952704000000L, "USD", "$", 2, "<p>The plant for people who travel. Forget it for six weeks and it won't hold it against you.</p>", "The plant for people who travel. Forget it for six weeks and it won't hold it against you.", "[\"Water it once a month\",\"Happy in full sun\"]", false, true, "Cactus in terracotta", null, 19m, 30, "cactus in terracotta", 10028, "[{\"Name\":\"Height\",\"Value\":\"14 cm\"},{\"Name\":\"Pot\",\"Value\":\"Terracotta, 8 cm\"}]", 34, "Small, blue and hard to kill.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309192298496000000L, "USD", "$", 2, "<p>They begin as the ends of table legs. A single flower from the roadside is enough.</p>", "They begin as the ends of table legs. A single flower from the roadside is enough.", "[\"Takes fresh flowers, thanks to the glass inside\",\"Turned from offcuts of a furniture maker\"]", false, true, "Walnut bud vases", null, 44m, 30, "walnut bud vases", 10029, "[{\"Name\":\"Material\",\"Value\":\"Walnut, glass\"},{\"Name\":\"Pieces\",\"Value\":\"2\"},{\"Name\":\"Height\",\"Value\":\"14 and 19 cm\"}]", 12, "Two turned walnut vases with a glass tube inside for water.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("0000272e-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309189644288000000L, "USD", "$", 3, "<p>Woven in a mill that has made blankets since 1890 and still washes them in soft river water.</p>", "Woven in a mill that has made blankets since 1890 and still washes them in soft river water.", "[\"Pure new wool\",\"Airs clean, so it rarely needs a wash\"]", true, true, "Wool throw", 110m, 89m, 30, "wool throw", 10030, "[{\"Name\":\"Material\",\"Value\":\"100% wool\"},{\"Name\":\"Size\",\"Value\":\"130 \\u00D7 180 cm\"},{\"Name\":\"Weight\",\"Value\":\"1.1 kg\"},{\"Name\":\"Made in\",\"Value\":\"Ireland\"}]", 21, "A heavy, soft throw for the sofa and for whoever gets there first.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309186990080000000L, "USD", "$", 2, "<p>One slap in the middle and it looks like the picture again.</p>", "One slap in the middle and it looks like the picture again.", "[\"The cover comes off and goes in the wash\",\"Filled with feathers, not foam\"]", false, true, "Linen cushion", null, 36m, 30, "linen cushion", 10031, "[{\"Name\":\"Material\",\"Value\":\"Linen, feathers\"},{\"Name\":\"Size\",\"Value\":\"50 \\u00D7 50 cm\"}]", 52, "Washed linen over a feather cushion that keeps its shape.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002730-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309184335872000000L, "USD", "$", 3, "<p>The frame is steamed and bent from a single strip of oak, so it has only one joint. Try to find it.</p>", "The frame is steamed and bent from a single strip of oak, so it has only one joint. Try to find it.", "[\"Hangs on one screw\",\"The oak is oiled, not varnished\"]", false, true, "Round oak mirror", 155m, 125m, 30, "round oak mirror", 10032, "[{\"Name\":\"Material\",\"Value\":\"Oak, glass\"},{\"Name\":\"Diameter\",\"Value\":\"60 cm\"},{\"Name\":\"Weight\",\"Value\":\"4.2 kg\"}]", 8, "Sixty centimetres of clear glass in a slim oak ring.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, 24 },
                { new Guid("00002731-0001-4000-8000-000000000000"), new Guid("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"), 1309181681664000000L, "USD", "$", 2, "<p>Seagrass is tougher than straw and smells faintly of hay for the first days.</p>", "Seagrass is tougher than straw and smells faintly of hay for the first days.", "[\"Holds its shape when it\\u0027s empty\",\"Woven by hand\"]", false, true, "Woven basket", null, 45m, 30, "woven basket", 10033, "[{\"Name\":\"Material\",\"Value\":\"Seagrass\"},{\"Name\":\"Size\",\"Value\":\"40 \\u00D7 38 cm\"},{\"Name\":\"Carries\",\"Value\":\"20 kg\"}]", 26, "Blankets, toys or firewood: it swallows them all and looks tidy.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002732-0001-4000-8000-000000000000"), new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), 1309179027456000000L, "USD", "$", 2, "<p>The hands glide instead of jumping, so the only thing you hear is the room.</p>", "The hands glide instead of jumping, so the only thing you hear is the room.", "[\"No ticking\",\"Runs a year on one battery\"]", false, true, "Oak wall clock", null, 52m, 30, "oak wall clock", 10034, "[{\"Name\":\"Material\",\"Value\":\"Oak veneer\"},{\"Name\":\"Diameter\",\"Value\":\"30 cm\"},{\"Name\":\"Battery\",\"Value\":\"1 \\u00D7 AA\"}]", 22, "A silent movement behind an oak face, readable from across the room.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002733-0001-4000-8000-000000000000"), new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), 1309176373248000000L, "USD", "$", 2, "<p>The clock from the platform, without the train you missed.</p>", "The clock from the platform, without the train you missed.", "[\"Readable from ten metres\",\"Glass front, steel rim\"]", false, true, "Station wall clock", null, 46m, 30, "station wall clock", 10035, "[{\"Name\":\"Material\",\"Value\":\"Steel, glass\"},{\"Name\":\"Diameter\",\"Value\":\"32 cm\"},{\"Name\":\"Battery\",\"Value\":\"1 \\u00D7 AA\"}]", 19, "Big numbers, a black rim and a thin red second hand.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002734-0001-4000-8000-000000000000"), new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), 1309173719040000000L, "USD", "$", 2, "<p>Put it across the room. By the time you have turned it off, you are up.</p>", "Put it across the room. By the time you have turned it off, you are up.", "[\"No phone in the bedroom\",\"A light at the back for the night\"]", false, true, "Twin-bell alarm clock", null, 38m, 30, "twin-bell alarm clock", 10036, "[{\"Name\":\"Material\",\"Value\":\"Steel\"},{\"Name\":\"Height\",\"Value\":\"17 cm\"},{\"Name\":\"Battery\",\"Value\":\"1 \\u00D7 AA\"}]", 24, "Loud enough for the heaviest sleeper, and handsome the rest of the day.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002735-0001-4000-8000-000000000000"), new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), 1309171064832000000L, "USD", "$", 2, "<p>Two walls of steel with nothing between them. Ice from the morning is still ice in the evening.</p>", "Two walls of steel with nothing between them. Ice from the morning is still ice in the evening.", "[\"Cold for 24 hours, hot for 12\",\"Fits a car\\u0027s cup holder\",\"No plastic touches the water\"]", false, true, "Insulated bottle", null, 36m, 30, "insulated bottle", 10037, "[{\"Name\":\"Material\",\"Value\":\"Stainless steel\"},{\"Name\":\"Capacity\",\"Value\":\"500 ml\"},{\"Name\":\"Weight\",\"Value\":\"310 g\"}]", 64, "Cold for a day, hot for twelve hours, and it never sweats on the desk.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002736-0001-4000-8000-000000000000"), new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), 1309168410624000000L, "USD", "$", 2, "<p>Dots guide a line and disappear in a drawing. The paper takes ink, pencil and a careful watercolor.</p>", "Dots guide a line and disappear in a drawing. The paper takes ink, pencil and a careful watercolor.", "[\"Lies flat on both sides\",\"Ink doesn\\u0027t show through\"]", false, true, "Dotted sketchbook", null, 16m, 30, "dotted sketchbook", 10038, "[{\"Name\":\"Pages\",\"Value\":\"100\"},{\"Name\":\"Size\",\"Value\":\"A5\"},{\"Name\":\"Paper\",\"Value\":\"120 g, recycled\"}]", 0, "A hundred dotted pages that lie flat, bound with a black wire.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002737-0001-4000-8000-000000000000"), new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), 1309165756416000000L, "USD", "$", 2, "<p>It comes shining and turns dark where you hold it. After a year, no other pen looks like yours.</p>", "It comes shining and turns dark where you hold it. After a year, no other pen looks like yours.", "[\"Takes any standard refill\",\"Hexagonal, so it doesn\\u0027t roll away\"]", false, true, "Brass pen", null, 32m, 30, "brass pen", 10039, "[{\"Name\":\"Material\",\"Value\":\"Solid brass\"},{\"Name\":\"Length\",\"Value\":\"13.5 cm\"},{\"Name\":\"Weight\",\"Value\":\"38 g\"}]", 41, "A solid brass pen with a weight that slows your handwriting down.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002738-0001-4000-8000-000000000000"), new Guid("747f6d66-7524-40ca-8494-f65e85b5ee5d"), 1309163102208000000L, "USD", "$", 2, "<p>Felt takes the echo out of a desk. Your colleagues on the call will notice before you do.</p>", "Felt takes the echo out of a desk. Your colleagues on the call will notice before you do.", "[\"Cork underneath, so it doesn\\u0027t slide\",\"A mouse runs on it without a pad\"]", true, true, "Wool desk mat", null, 49m, 30, "wool desk mat", 10040, "[{\"Name\":\"Material\",\"Value\":\"Merino wool felt, cork\"},{\"Name\":\"Size\",\"Value\":\"80 \\u00D7 30 cm\"},{\"Name\":\"Thickness\",\"Value\":\"4 mm\"}]", 33, "Thick felt that warms your wrists and quiets the keyboard.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), 1L, null },
                { new Guid("00002739-0001-4000-8000-000000000000"), new Guid("2c1f5b7e-6a43-4f0d-9a51-3f8e7b1c4d20"), 1309160448000000000L, "USD", "$", 3, "<p>A pack should disappear by the second hour. An aluminium frame carries the load to your hips, and the mesh back lets the air through.</p><p>Fits a sleeping bag below and three days of food above.</p>", "A pack should disappear by the second hour. An aluminium frame carries the load to your hips, and the mesh back lets the air through.\nFits a sleeping bag below and three days of food above.", "[\"The back adjusts to your height\",\"A rain cover in the bottom pocket\",\"Opens from the front too\"]", true, true, "Ridge 45 pack", null, 139m, 30, "ridge 45 pack", 10041, "[{\"Name\":\"Capacity\",\"Value\":\"45 litres\"},{\"Name\":\"Weight\",\"Value\":\"1.4 kg\"},{\"Name\":\"Material\",\"Value\":\"Recycled ripstop nylon\"},{\"Name\":\"Back length\",\"Value\":\"42 to 54 cm\"}]", 11, "Three days on your back, with the weight on your hips where it belongs.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("2c1f5b7e-6a43-4f0d-9a51-3f8e7b1c4d20"), 1309157793792000000L, "USD", "$", 3, "<p>Light enough to live in your suitcase, strong enough for a summit before lunch.</p>", "Light enough to live in your suitcase, strong enough for a summit before lunch.", "[\"Takes a two-litre water bladder\",\"Folds into its own lid\"]", false, true, "Day pack 20", 89m, 74m, 30, "day pack 20", 10042, "[{\"Name\":\"Capacity\",\"Value\":\"20 litres\"},{\"Name\":\"Weight\",\"Value\":\"0.6 kg\"},{\"Name\":\"Material\",\"Value\":\"Recycled nylon\"}]", 28, "Water, lunch, a jacket and room for what you find on the way.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("2c1f5b7e-6a43-4f0d-9a51-3f8e7b1c4d20"), 1309155139584000000L, "USD", "$", 2, "<p>Phone, clothes, sandwiches: what goes in dry comes out dry.</p>", "Phone, clothes, sandwiches: what goes in dry comes out dry.", "[\"Floats when it\\u0027s closed\",\"Welded seams, nothing to leak\"]", false, true, "Roll-top dry bag", null, 28m, 30, "roll-top dry bag", 10043, "[{\"Name\":\"Capacity\",\"Value\":\"15 litres\"},{\"Name\":\"Weight\",\"Value\":\"290 g\"},{\"Name\":\"Material\",\"Value\":\"Coated polyester\"}]", 57, "Roll it three times, clip it, and let it fall in the river.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("2c1f5b7e-6a43-4f0d-9a51-3f8e7b1c4d20"), 1309152485376000000L, "USD", "$", 3, "<p>Stretch mesh hugs you as you breathe. Poles go on the front without stopping.</p>", "Stretch mesh hugs you as you breathe. Poles go on the front without stopping.", "[\"Two 500 ml soft flasks included\",\"No bounce, even downhill\"]", false, true, "Trail vest", null, 68m, 30, "trail vest", 10044, "[{\"Name\":\"Capacity\",\"Value\":\"8 litres\"},{\"Name\":\"Weight\",\"Value\":\"240 g\"},{\"Name\":\"Sizes\",\"Value\":\"S to XL\"}]", 16, "Sits still while you run, with water where your hand already is.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("0000273d-0001-4000-8000-000000000000"), new Guid("2c1f5b7e-6a43-4f0d-9a51-3f8e7b1c4d20"), 1309149831168000000L, "USD", "$", 2, "<p>Turn it round and your snacks are in front of you without breaking stride.</p>", "Turn it round and your snacks are in front of you without breaking stride.", "[\"Water-resistant zippers\",\"Turns into a shoulder bag\"]", false, true, "Hip pack", null, 32m, 30, "hip pack", 10045, "[{\"Name\":\"Capacity\",\"Value\":\"2 litres\"},{\"Name\":\"Weight\",\"Value\":\"160 g\"},{\"Name\":\"Material\",\"Value\":\"Recycled nylon\"}]", 49, "For the walk that needs a phone, a snack and nothing on your back.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"), 1309147176960000000L, "USD", "$", 3, "<p>The inner tent and the fly go up together, so the inside stays dry when you pitch it in the rain.</p><p>Each of you carries less than a kilo.</p>", "The inner tent and the fly go up together, so the inside stays dry when you pitch it in the rain.\nEach of you carries less than a kilo.", "[\"Two doors, so nobody climbs over anybody\",\"Stands without pegs\",\"Keeps out 3,000 mm of rain\"]", true, true, "Two-person tent", 179m, 139m, 30, "two-person tent", 10046, "[{\"Name\":\"Sleeps\",\"Value\":\"2\"},{\"Name\":\"Weight\",\"Value\":\"1.9 kg\"},{\"Name\":\"Packed size\",\"Value\":\"44 \\u00D7 14 cm\"},{\"Name\":\"Seasons\",\"Value\":\"3\"}]", 7, "Up in four minutes, dry in a storm, and light enough to share the load.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"), 1309144522752000000L, "USD", "$", 3, "<p>Down holds more warmth for its weight than anything made in a lab. Keep it loose at home and it stays lofty for years.</p>", "Down holds more warmth for its weight than anything made in a lab. Keep it loose at home and it stays lofty for years.", "[\"Down from farms that treat their birds well\",\"Two zip together into one\"]", true, true, "Down sleeping bag", null, 128m, 30, "down sleeping bag", 10047, "[{\"Name\":\"Comfort\",\"Value\":\"\\u22125 \\u00B0C\"},{\"Name\":\"Weight\",\"Value\":\"980 g\"},{\"Name\":\"Filling\",\"Value\":\"650 fill down\"},{\"Name\":\"Length\",\"Value\":\"Up to 190 cm\"}]", 14, "Warm to minus five, and it packs down to the size of a loaf.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("00002740-0001-4000-8000-000000000000"), new Guid("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"), 1309141868544000000L, "USD", "$", 3, "<p>A thin layer of insulation inside keeps the cold of the ground where it is.</p>", "A thin layer of insulation inside keeps the cold of the ground where it is.", "[\"Up in twelve breaths\",\"Doesn\\u0027t crackle when you turn\"]", false, true, "Trail sleeping mat", null, 64m, 30, "trail sleeping mat", 10048, "[{\"Name\":\"Size\",\"Value\":\"183 \\u00D7 55 \\u00D7 6 cm\"},{\"Name\":\"Weight\",\"Value\":\"470 g\"},{\"Name\":\"Warmth\",\"Value\":\"R-value 3.2\"}]", 33, "Six centimetres of air between you and the stones.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("00002741-0001-4000-8000-000000000000"), new Guid("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"), 1309139214336000000L, "USD", "$", 2, "<p>Warm light for the evening, white for finding the tent peg you dropped.</p>", "Warm light for the evening, white for finding the tent peg you dropped.", "[\"Eighty hours on low\",\"Charges your phone once\"]", false, true, "Rechargeable lantern", null, 38m, 30, "rechargeable lantern", 10049, "[{\"Name\":\"Brightness\",\"Value\":\"10 to 400 lumens\"},{\"Name\":\"Charging\",\"Value\":\"USB-C\"},{\"Name\":\"Weight\",\"Value\":\"250 g\"},{\"Name\":\"Protection\",\"Value\":\"IPX5\"}]", 45, "Enough light for a card game, and enough power for a flat phone.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("00002742-0001-4000-8000-000000000000"), new Guid("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"), 1309136560128000000L, "USD", "$", 2, "<p>One button, no menu. Hold it for dim, tap it for bright.</p>", "One button, no menu. Hold it for dim, tap it for bright.", "[\"Red light for the tent\",\"Locks, so it can\\u0027t turn on in your bag\"]", false, true, "Headlamp", null, 42m, 30, "headlamp", 10050, "[{\"Name\":\"Brightness\",\"Value\":\"Up to 450 lumens\"},{\"Name\":\"Range\",\"Value\":\"90 m\"},{\"Name\":\"Weight\",\"Value\":\"78 g\"},{\"Name\":\"Charging\",\"Value\":\"USB-C\"}]", 61, "Light where you look, and a red one that lets the others sleep.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("00002743-0001-4000-8000-000000000000"), new Guid("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"), 1309133905920000000L, "USD", "$", 2, "<p>The poles find each other by themselves. Sit down before the water boils.</p>", "The poles find each other by themselves. Sit down before the water boils.", "[\"Holds 120 kg\",\"One piece of cord inside, so no part gets lost\"]", true, true, "Packable camp chair", 72m, 58m, 30, "packable camp chair", 10051, "[{\"Name\":\"Weight\",\"Value\":\"890 g\"},{\"Name\":\"Packed size\",\"Value\":\"35 \\u00D7 11 cm\"},{\"Name\":\"Carries\",\"Value\":\"120 kg\"}]", 22, "A real chair in a bag the size of a water bottle.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("00002744-0001-4000-8000-000000000000"), new Guid("b75e2a90-1f38-4c9d-a6b4-7e0d3c8f1a42"), 1309131251712000000L, "USD", "$", 2, "<p>Steady enough for a pot for two, small enough to forget in a pocket.</p>", "Steady enough for a pot for two, small enough to forget in a pocket.", "[\"Lights itself with a click\",\"Folds into a mug\"]", false, true, "Canister stove", null, 46m, 30, "canister stove", 10052, "[{\"Name\":\"Weight\",\"Value\":\"83 g\"},{\"Name\":\"Power\",\"Value\":\"2,600 W\"},{\"Name\":\"Fuel\",\"Value\":\"Screw-on gas canister, not included\"}]", 38, "Boils half a litre in under three minutes and fits in a mug.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("00002745-0001-4000-8000-000000000000"), new Guid("b75e2a90-1f38-4c9d-a6b4-7e0d3c8f1a42"), 1309128597504000000L, "USD", "$", 2, "<p>Titanium turns blue and gold over a flame. That's a medal, not damage.</p>", "Titanium turns blue and gold over a flame. That's a medal, not damage.", "[\"Doesn\\u0027t rust or taste of metal\",\"Litre marks on the inside\"]", false, true, "Titanium pot", null, 54m, 30, "titanium pot", 10053, "[{\"Name\":\"Capacity\",\"Value\":\"900 ml\"},{\"Name\":\"Weight\",\"Value\":\"148 g\"},{\"Name\":\"Material\",\"Value\":\"Titanium\"}]", 25, "A pot, a pan and two bowls that weigh as much as an apple.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("00002746-0001-4000-8000-000000000000"), new Guid("b75e2a90-1f38-4c9d-a6b4-7e0d3c8f1a42"), 1309125943296000000L, "USD", "$", 2, "<p>The mug your grandparents had, for the same reasons.</p>", "The mug your grandparents had, for the same reasons.", "[\"Goes straight on the fire\",\"Doesn\\u0027t break\"]", false, true, "Enamel camp mug", null, 12m, 30, "enamel camp mug", 10054, "[{\"Name\":\"Capacity\",\"Value\":\"350 ml\"},{\"Name\":\"Weight\",\"Value\":\"130 g\"},{\"Name\":\"Material\",\"Value\":\"Enamelled steel\"}]", 140, "Falls on stones, gets a chip, tells a story.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("00002747-0001-4000-8000-000000000000"), new Guid("b75e2a90-1f38-4c9d-a6b4-7e0d3c8f1a42"), 1309123289088000000L, "USD", "$", 2, "<p>Fill it with boiling water for five minutes first, and it keeps its promise until night.</p>", "Fill it with boiling water for five minutes first, and it keeps its promise until night.", "[\"Hot for 18 hours\",\"The cap is a cup\"]", false, true, "Steel flask", null, 34m, 30, "steel flask", 10055, "[{\"Name\":\"Capacity\",\"Value\":\"750 ml\"},{\"Name\":\"Weight\",\"Value\":\"420 g\"},{\"Name\":\"Material\",\"Value\":\"Stainless steel\"}]", 52, "Tea from the kitchen, still hot at the top.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("00002748-0001-4000-8000-000000000000"), new Guid("e49c6d03-8b2e-4a75-9f17-5c3a0b6d2e53"), 1309120634880000000L, "USD", "$", 3, "<p>Good rain gear is mostly about not getting wet from the inside. Open the zips under your arms and climb on.</p>", "Good rain gear is mostly about not getting wet from the inside. Open the zips under your arms and climb on.", "[\"Zips under the arms\",\"The hood fits over a helmet\",\"Repaired for free, for life\"]", true, true, "Rain shell", 149m, 119m, 30, "rain shell", 10056, "[{\"Name\":\"Waterproof\",\"Value\":\"20,000 mm\"},{\"Name\":\"Weight\",\"Value\":\"340 g\"},{\"Name\":\"Material\",\"Value\":\"Recycled three-layer nylon\"},{\"Name\":\"Sizes\",\"Value\":\"XS to XXL\"}]", 18, "Three layers against the rain, and air holes for the climb.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("00002749-0001-4000-8000-000000000000"), new Guid("e49c6d03-8b2e-4a75-9f17-5c3a0b6d2e53"), 1309117980672000000L, "USD", "$", 3, "<p>They take a fifth of the load off your knees downhill, and hold up a tarp at lunch.</p>", "They take a fifth of the load off your knees downhill, and hold up a tarp at lunch.", "[\"Cork grips that don\\u0027t get slippery\",\"Fold to 37 cm\"]", false, true, "Trekking poles", null, 78m, 30, "trekking poles", 10057, "[{\"Name\":\"Length\",\"Value\":\"110 to 130 cm\"},{\"Name\":\"Weight\",\"Value\":\"480 g a pair\"},{\"Name\":\"Material\",\"Value\":\"Aluminium, cork\"}]", 30, "Your knees will notice them on the way down.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, 24 },
                { new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("e49c6d03-8b2e-4a75-9f17-5c3a0b6d2e53"), 1309115326464000000L, "USD", "$", 2, "<p>Merino is thin, warm and keeps working when it's soaked. Wear it under a helmet or under the stars.</p>", "Merino is thin, warm and keeps working when it's soaked. Wear it under a helmet or under the stars.", "[\"Doesn\\u0027t itch\",\"Doesn\\u0027t smell after three days\"]", false, true, "Merino beanie", null, 26m, 30, "merino beanie", 10058, "[{\"Name\":\"Material\",\"Value\":\"100% merino wool\"},{\"Name\":\"Weight\",\"Value\":\"55 g\"},{\"Name\":\"Size\",\"Value\":\"One size\"}]", 73, "Warm when it's wet, and it doesn't itch.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("e49c6d03-8b2e-4a75-9f17-5c3a0b6d2e53"), 1309112672256000000L, "USD", "$", 2, "<p>If you wear a hole in them, send us the hole and we send you a pair.</p>", "If you wear a hole in them, send us the hole and we send you a pair.", "[\"Guaranteed for life\",\"No seam at the toes\"]", false, true, "Hiking socks", null, 19m, 30, "hiking socks", 10059, "[{\"Name\":\"Material\",\"Value\":\"Merino wool, nylon\"},{\"Name\":\"Height\",\"Value\":\"Mid-calf\"},{\"Name\":\"Sizes\",\"Value\":\"36 to 47\"}]", 95, "Cushioned at the heel, thin on top, and no blisters.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null },
                { new Guid("0000274c-0001-4000-8000-000000000000"), new Guid("e49c6d03-8b2e-4a75-9f17-5c3a0b6d2e53"), 1309110018048000000L, "USD", "$", 2, "<p>Learn it once on a Sunday. It might be the most useful thing in your bag, and it's certainly the lightest.</p>", "Learn it once on a Sunday. It might be the most useful thing in your bag, and it's certainly the lightest.", "[\"Glows in the dark\",\"Scales for the common hiking maps\"]", false, true, "Field compass", null, 24m, 30, "field compass", 10060, "[{\"Name\":\"Size\",\"Value\":\"11 \\u00D7 6 cm\"},{\"Name\":\"Weight\",\"Value\":\"36 g\"},{\"Name\":\"Accuracy\",\"Value\":\"\\u00B12\\u00B0\"}]", 42, "It never needs a signal, a battery or an update.", new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), 1L, null }
            });

        migrationBuilder.InsertData(
            table: "RoleClaims",
            columns: new[] { "Id", "ClaimType", "ClaimValue", "RoleId" },
            values: new object[,]
            {
                { -2015339100, "features", "3.1", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8") },
                { -1899034957, "features", "3.3", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9") },
                { -1778464150, "features", "3.0", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8") },
                { -1436897786, "features", "4.0", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8") },
                { -1265410091, "features", "3.2", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9") },
                { -1195065313, "features", "3.3", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8") },
                { -859471538, "features", "4.0", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9") },
                { -400691465, "features", "3.2", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8") },
                { -289085816, "features", "3.0", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9") },
                { -164301158, "features", "3.1", new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9") }
            });

        migrationBuilder.InsertData(
            table: "UserRoles",
            columns: new[] { "RoleId", "UserId", "TenantId" },
            values: new object[,]
            {
                { new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9"), new Guid("2ff71671-a1d6-4f97-abb9-d87d7b47d6e8"), new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2") },
                { new Guid("7ff71671-a1d6-5f97-abb9-d87d7b47d6ea"), new Guid("3ff71671-a1d6-4f97-abb9-d87d7b47d6e6"), new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2") },
                { new Guid("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8"), new Guid("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4"), new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1") },
                { new Guid("7ff71671-a1d6-5f97-abb9-d87d7b47d6e9"), new Guid("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5"), new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1") }
            });

        migrationBuilder.InsertData(
            table: "ProductRatings",
            columns: new[] { "Id", "CreatedOn", "ProductId", "RaterId", "Stars", "TenantId", "UserId" },
            values: new object[,]
            {
                { new Guid("00002711-0002-4000-8000-000000000001"), 1309273694208000000L, new Guid("00002711-0001-4000-8000-000000000000"), new Guid("00002711-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002711-0002-4000-8000-000000000002"), 1309280772096000000L, new Guid("00002711-0001-4000-8000-000000000000"), new Guid("00002711-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002711-0002-4000-8000-000000000003"), 1309287849984000000L, new Guid("00002711-0001-4000-8000-000000000000"), new Guid("00002711-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002711-0002-4000-8000-000000000004"), 1309294927872000000L, new Guid("00002711-0001-4000-8000-000000000000"), new Guid("00002711-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002711-0002-4000-8000-000000000005"), 1309302005760000000L, new Guid("00002711-0001-4000-8000-000000000000"), new Guid("00002711-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002711-0002-4000-8000-000000000006"), 1309309083648000000L, new Guid("00002711-0001-4000-8000-000000000000"), new Guid("00002711-0002-4000-8000-000000000006"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002711-0002-4000-8000-000000000007"), 1309316161536000000L, new Guid("00002711-0001-4000-8000-000000000000"), new Guid("00002711-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000001"), 1309271040000000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000002"), 1309278117888000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000003"), 1309285195776000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000004"), 1309292273664000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000005"), 1309299351552000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000006"), 1309306429440000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000007"), 1309313507328000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002712-0002-4000-8000-000000000008"), 1309320585216000000L, new Guid("00002712-0001-4000-8000-000000000000"), new Guid("00002712-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000001"), 1309268385792000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000002"), 1309275463680000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000003"), 1309282541568000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000004"), 1309289619456000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000005"), 1309296697344000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000006"), 1309303775232000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000007"), 1309310853120000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000007"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000008"), 1309317931008000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002713-0002-4000-8000-000000000009"), 1309325008896000000L, new Guid("00002713-0001-4000-8000-000000000000"), new Guid("00002713-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000001"), 1309265731584000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000002"), 1309272809472000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000003"), 1309279887360000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000004"), 1309286965248000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000004"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000005"), 1309294043136000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000006"), 1309301121024000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000007"), 1309308198912000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000008"), 1309315276800000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000008"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-000000000009"), 1309322354688000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002714-0002-4000-8000-00000000000a"), 1309329432576000000L, new Guid("00002714-0001-4000-8000-000000000000"), new Guid("00002714-0002-4000-8000-00000000000a"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002715-0002-4000-8000-000000000001"), 1309263077376000000L, new Guid("00002715-0001-4000-8000-000000000000"), new Guid("00002715-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002715-0002-4000-8000-000000000002"), 1309270155264000000L, new Guid("00002715-0001-4000-8000-000000000000"), new Guid("00002715-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002715-0002-4000-8000-000000000003"), 1309277233152000000L, new Guid("00002715-0001-4000-8000-000000000000"), new Guid("00002715-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002715-0002-4000-8000-000000000004"), 1309284311040000000L, new Guid("00002715-0001-4000-8000-000000000000"), new Guid("00002715-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002715-0002-4000-8000-000000000005"), 1309291388928000000L, new Guid("00002715-0001-4000-8000-000000000000"), new Guid("00002715-0002-4000-8000-000000000005"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002715-0002-4000-8000-000000000006"), 1309298466816000000L, new Guid("00002715-0001-4000-8000-000000000000"), new Guid("00002715-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002716-0002-4000-8000-000000000001"), 1309260423168000000L, new Guid("00002716-0001-4000-8000-000000000000"), new Guid("00002716-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002716-0002-4000-8000-000000000002"), 1309267501056000000L, new Guid("00002716-0001-4000-8000-000000000000"), new Guid("00002716-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002716-0002-4000-8000-000000000003"), 1309274578944000000L, new Guid("00002716-0001-4000-8000-000000000000"), new Guid("00002716-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002716-0002-4000-8000-000000000004"), 1309281656832000000L, new Guid("00002716-0001-4000-8000-000000000000"), new Guid("00002716-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002716-0002-4000-8000-000000000005"), 1309288734720000000L, new Guid("00002716-0001-4000-8000-000000000000"), new Guid("00002716-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002716-0002-4000-8000-000000000006"), 1309295812608000000L, new Guid("00002716-0001-4000-8000-000000000000"), new Guid("00002716-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002716-0002-4000-8000-000000000007"), 1309302890496000000L, new Guid("00002716-0001-4000-8000-000000000000"), new Guid("00002716-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000001"), 1309257768960000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000002"), 1309264846848000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000003"), 1309271924736000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000004"), 1309279002624000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000005"), 1309286080512000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000006"), 1309293158400000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000006"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000007"), 1309300236288000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002717-0002-4000-8000-000000000008"), 1309307314176000000L, new Guid("00002717-0001-4000-8000-000000000000"), new Guid("00002717-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000001"), 1309255114752000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000002"), 1309262192640000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000003"), 1309269270528000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000004"), 1309276348416000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000005"), 1309283426304000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000006"), 1309290504192000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000007"), 1309297582080000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000007"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000008"), 1309304659968000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002718-0002-4000-8000-000000000009"), 1309311737856000000L, new Guid("00002718-0001-4000-8000-000000000000"), new Guid("00002718-0002-4000-8000-000000000009"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000001"), 1309252460544000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000002"), 1309259538432000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000003"), 1309266616320000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000004"), 1309273694208000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000004"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000005"), 1309280772096000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000006"), 1309287849984000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000007"), 1309294927872000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000008"), 1309302005760000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-000000000009"), 1309309083648000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002719-0002-4000-8000-00000000000a"), 1309316161536000000L, new Guid("00002719-0001-4000-8000-000000000000"), new Guid("00002719-0002-4000-8000-00000000000a"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271a-0002-4000-8000-000000000001"), 1309249806336000000L, new Guid("0000271a-0001-4000-8000-000000000000"), new Guid("0000271a-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271a-0002-4000-8000-000000000002"), 1309256884224000000L, new Guid("0000271a-0001-4000-8000-000000000000"), new Guid("0000271a-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271a-0002-4000-8000-000000000003"), 1309263962112000000L, new Guid("0000271a-0001-4000-8000-000000000000"), new Guid("0000271a-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271a-0002-4000-8000-000000000004"), 1309271040000000000L, new Guid("0000271a-0001-4000-8000-000000000000"), new Guid("0000271a-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271a-0002-4000-8000-000000000005"), 1309278117888000000L, new Guid("0000271a-0001-4000-8000-000000000000"), new Guid("0000271a-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271a-0002-4000-8000-000000000006"), 1309285195776000000L, new Guid("0000271a-0001-4000-8000-000000000000"), new Guid("0000271a-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271b-0002-4000-8000-000000000001"), 1309247152128000000L, new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("0000271b-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271b-0002-4000-8000-000000000002"), 1309254230016000000L, new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("0000271b-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271b-0002-4000-8000-000000000003"), 1309261307904000000L, new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("0000271b-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271b-0002-4000-8000-000000000004"), 1309268385792000000L, new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("0000271b-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271b-0002-4000-8000-000000000005"), 1309275463680000000L, new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("0000271b-0002-4000-8000-000000000005"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271b-0002-4000-8000-000000000006"), 1309282541568000000L, new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("0000271b-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271b-0002-4000-8000-000000000007"), 1309289619456000000L, new Guid("0000271b-0001-4000-8000-000000000000"), new Guid("0000271b-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000001"), 1309244497920000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000002"), 1309251575808000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000003"), 1309258653696000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000004"), 1309265731584000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000005"), 1309272809472000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000006"), 1309279887360000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000006"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000007"), 1309286965248000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271c-0002-4000-8000-000000000008"), 1309294043136000000L, new Guid("0000271c-0001-4000-8000-000000000000"), new Guid("0000271c-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000001"), 1309241843712000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000002"), 1309248921600000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000003"), 1309255999488000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000004"), 1309263077376000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000005"), 1309270155264000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000006"), 1309277233152000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000007"), 1309284311040000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000008"), 1309291388928000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271d-0002-4000-8000-000000000009"), 1309298466816000000L, new Guid("0000271d-0001-4000-8000-000000000000"), new Guid("0000271d-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000001"), 1309239189504000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000001"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000002"), 1309246267392000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000003"), 1309253345280000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000004"), 1309260423168000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000005"), 1309267501056000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000006"), 1309274578944000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000007"), 1309281656832000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000007"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000008"), 1309288734720000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-000000000009"), 1309295812608000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271e-0002-4000-8000-00000000000a"), 1309302890496000000L, new Guid("0000271e-0001-4000-8000-000000000000"), new Guid("0000271e-0002-4000-8000-00000000000a"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271f-0002-4000-8000-000000000001"), 1309236535296000000L, new Guid("0000271f-0001-4000-8000-000000000000"), new Guid("0000271f-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271f-0002-4000-8000-000000000002"), 1309243613184000000L, new Guid("0000271f-0001-4000-8000-000000000000"), new Guid("0000271f-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271f-0002-4000-8000-000000000003"), 1309250691072000000L, new Guid("0000271f-0001-4000-8000-000000000000"), new Guid("0000271f-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271f-0002-4000-8000-000000000004"), 1309257768960000000L, new Guid("0000271f-0001-4000-8000-000000000000"), new Guid("0000271f-0002-4000-8000-000000000004"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271f-0002-4000-8000-000000000005"), 1309264846848000000L, new Guid("0000271f-0001-4000-8000-000000000000"), new Guid("0000271f-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000271f-0002-4000-8000-000000000006"), 1309271924736000000L, new Guid("0000271f-0001-4000-8000-000000000000"), new Guid("0000271f-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002720-0002-4000-8000-000000000001"), 1309233881088000000L, new Guid("00002720-0001-4000-8000-000000000000"), new Guid("00002720-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002720-0002-4000-8000-000000000002"), 1309240958976000000L, new Guid("00002720-0001-4000-8000-000000000000"), new Guid("00002720-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002720-0002-4000-8000-000000000003"), 1309248036864000000L, new Guid("00002720-0001-4000-8000-000000000000"), new Guid("00002720-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002720-0002-4000-8000-000000000004"), 1309255114752000000L, new Guid("00002720-0001-4000-8000-000000000000"), new Guid("00002720-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002720-0002-4000-8000-000000000005"), 1309262192640000000L, new Guid("00002720-0001-4000-8000-000000000000"), new Guid("00002720-0002-4000-8000-000000000005"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002720-0002-4000-8000-000000000006"), 1309269270528000000L, new Guid("00002720-0001-4000-8000-000000000000"), new Guid("00002720-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002720-0002-4000-8000-000000000007"), 1309276348416000000L, new Guid("00002720-0001-4000-8000-000000000000"), new Guid("00002720-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000001"), 1309231226880000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000002"), 1309238304768000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000003"), 1309245382656000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000004"), 1309252460544000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000005"), 1309259538432000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000006"), 1309266616320000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000007"), 1309273694208000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002721-0002-4000-8000-000000000008"), 1309280772096000000L, new Guid("00002721-0001-4000-8000-000000000000"), new Guid("00002721-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000001"), 1309228572672000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000002"), 1309235650560000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000003"), 1309242728448000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000004"), 1309249806336000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000005"), 1309256884224000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000006"), 1309263962112000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000006"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000007"), 1309271040000000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000008"), 1309278117888000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002722-0002-4000-8000-000000000009"), 1309285195776000000L, new Guid("00002722-0001-4000-8000-000000000000"), new Guid("00002722-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000001"), 1309225918464000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000002"), 1309232996352000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000003"), 1309240074240000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000004"), 1309247152128000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000005"), 1309254230016000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000006"), 1309261307904000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000007"), 1309268385792000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000007"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000008"), 1309275463680000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-000000000009"), 1309282541568000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-000000000009"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002723-0002-4000-8000-00000000000a"), 1309289619456000000L, new Guid("00002723-0001-4000-8000-000000000000"), new Guid("00002723-0002-4000-8000-00000000000a"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002724-0002-4000-8000-000000000001"), 1309223264256000000L, new Guid("00002724-0001-4000-8000-000000000000"), new Guid("00002724-0002-4000-8000-000000000001"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002724-0002-4000-8000-000000000002"), 1309230342144000000L, new Guid("00002724-0001-4000-8000-000000000000"), new Guid("00002724-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002724-0002-4000-8000-000000000003"), 1309237420032000000L, new Guid("00002724-0001-4000-8000-000000000000"), new Guid("00002724-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002724-0002-4000-8000-000000000004"), 1309244497920000000L, new Guid("00002724-0001-4000-8000-000000000000"), new Guid("00002724-0002-4000-8000-000000000004"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002724-0002-4000-8000-000000000005"), 1309251575808000000L, new Guid("00002724-0001-4000-8000-000000000000"), new Guid("00002724-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002724-0002-4000-8000-000000000006"), 1309258653696000000L, new Guid("00002724-0001-4000-8000-000000000000"), new Guid("00002724-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002725-0002-4000-8000-000000000001"), 1309220610048000000L, new Guid("00002725-0001-4000-8000-000000000000"), new Guid("00002725-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002725-0002-4000-8000-000000000002"), 1309227687936000000L, new Guid("00002725-0001-4000-8000-000000000000"), new Guid("00002725-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002725-0002-4000-8000-000000000003"), 1309234765824000000L, new Guid("00002725-0001-4000-8000-000000000000"), new Guid("00002725-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002725-0002-4000-8000-000000000004"), 1309241843712000000L, new Guid("00002725-0001-4000-8000-000000000000"), new Guid("00002725-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002725-0002-4000-8000-000000000005"), 1309248921600000000L, new Guid("00002725-0001-4000-8000-000000000000"), new Guid("00002725-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002725-0002-4000-8000-000000000006"), 1309255999488000000L, new Guid("00002725-0001-4000-8000-000000000000"), new Guid("00002725-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002725-0002-4000-8000-000000000007"), 1309263077376000000L, new Guid("00002725-0001-4000-8000-000000000000"), new Guid("00002725-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000001"), 1309217955840000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000002"), 1309225033728000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000003"), 1309232111616000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000004"), 1309239189504000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000005"), 1309246267392000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000005"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000006"), 1309253345280000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000007"), 1309260423168000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002726-0002-4000-8000-000000000008"), 1309267501056000000L, new Guid("00002726-0001-4000-8000-000000000000"), new Guid("00002726-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000001"), 1309215301632000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000002"), 1309222379520000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000003"), 1309229457408000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000004"), 1309236535296000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000005"), 1309243613184000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000006"), 1309250691072000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000006"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000007"), 1309257768960000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000008"), 1309264846848000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002727-0002-4000-8000-000000000009"), 1309271924736000000L, new Guid("00002727-0001-4000-8000-000000000000"), new Guid("00002727-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000001"), 1309212647424000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000002"), 1309219725312000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000003"), 1309226803200000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000004"), 1309233881088000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000005"), 1309240958976000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000006"), 1309248036864000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000007"), 1309255114752000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000008"), 1309262192640000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-000000000009"), 1309269270528000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002728-0002-4000-8000-00000000000a"), 1309276348416000000L, new Guid("00002728-0001-4000-8000-000000000000"), new Guid("00002728-0002-4000-8000-00000000000a"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002729-0002-4000-8000-000000000001"), 1309209993216000000L, new Guid("00002729-0001-4000-8000-000000000000"), new Guid("00002729-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002729-0002-4000-8000-000000000002"), 1309217071104000000L, new Guid("00002729-0001-4000-8000-000000000000"), new Guid("00002729-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002729-0002-4000-8000-000000000003"), 1309224148992000000L, new Guid("00002729-0001-4000-8000-000000000000"), new Guid("00002729-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002729-0002-4000-8000-000000000004"), 1309231226880000000L, new Guid("00002729-0001-4000-8000-000000000000"), new Guid("00002729-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002729-0002-4000-8000-000000000005"), 1309238304768000000L, new Guid("00002729-0001-4000-8000-000000000000"), new Guid("00002729-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002729-0002-4000-8000-000000000006"), 1309245382656000000L, new Guid("00002729-0001-4000-8000-000000000000"), new Guid("00002729-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272a-0002-4000-8000-000000000001"), 1309207339008000000L, new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("0000272a-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272a-0002-4000-8000-000000000002"), 1309214416896000000L, new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("0000272a-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272a-0002-4000-8000-000000000003"), 1309221494784000000L, new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("0000272a-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272a-0002-4000-8000-000000000004"), 1309228572672000000L, new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("0000272a-0002-4000-8000-000000000004"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272a-0002-4000-8000-000000000005"), 1309235650560000000L, new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("0000272a-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272a-0002-4000-8000-000000000006"), 1309242728448000000L, new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("0000272a-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272a-0002-4000-8000-000000000007"), 1309249806336000000L, new Guid("0000272a-0001-4000-8000-000000000000"), new Guid("0000272a-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000001"), 1309204684800000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000002"), 1309211762688000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000003"), 1309218840576000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000004"), 1309225918464000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000005"), 1309232996352000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000005"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000006"), 1309240074240000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000007"), 1309247152128000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272b-0002-4000-8000-000000000008"), 1309254230016000000L, new Guid("0000272b-0001-4000-8000-000000000000"), new Guid("0000272b-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000001"), 1309202030592000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000002"), 1309209108480000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000003"), 1309216186368000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000004"), 1309223264256000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000005"), 1309230342144000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000006"), 1309237420032000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000007"), 1309244497920000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000008"), 1309251575808000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272c-0002-4000-8000-000000000009"), 1309258653696000000L, new Guid("0000272c-0001-4000-8000-000000000000"), new Guid("0000272c-0002-4000-8000-000000000009"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000001"), 1309199376384000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000002"), 1309206454272000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000003"), 1309213532160000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000004"), 1309220610048000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000005"), 1309227687936000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000006"), 1309234765824000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000006"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000007"), 1309241843712000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000008"), 1309248921600000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-000000000009"), 1309255999488000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272d-0002-4000-8000-00000000000a"), 1309263077376000000L, new Guid("0000272d-0001-4000-8000-000000000000"), new Guid("0000272d-0002-4000-8000-00000000000a"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272e-0002-4000-8000-000000000001"), 1309196722176000000L, new Guid("0000272e-0001-4000-8000-000000000000"), new Guid("0000272e-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272e-0002-4000-8000-000000000002"), 1309203800064000000L, new Guid("0000272e-0001-4000-8000-000000000000"), new Guid("0000272e-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272e-0002-4000-8000-000000000003"), 1309210877952000000L, new Guid("0000272e-0001-4000-8000-000000000000"), new Guid("0000272e-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272e-0002-4000-8000-000000000004"), 1309217955840000000L, new Guid("0000272e-0001-4000-8000-000000000000"), new Guid("0000272e-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272e-0002-4000-8000-000000000005"), 1309225033728000000L, new Guid("0000272e-0001-4000-8000-000000000000"), new Guid("0000272e-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272e-0002-4000-8000-000000000006"), 1309232111616000000L, new Guid("0000272e-0001-4000-8000-000000000000"), new Guid("0000272e-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272f-0002-4000-8000-000000000001"), 1309194067968000000L, new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("0000272f-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272f-0002-4000-8000-000000000002"), 1309201145856000000L, new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("0000272f-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272f-0002-4000-8000-000000000003"), 1309208223744000000L, new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("0000272f-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272f-0002-4000-8000-000000000004"), 1309215301632000000L, new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("0000272f-0002-4000-8000-000000000004"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272f-0002-4000-8000-000000000005"), 1309222379520000000L, new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("0000272f-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272f-0002-4000-8000-000000000006"), 1309229457408000000L, new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("0000272f-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("0000272f-0002-4000-8000-000000000007"), 1309236535296000000L, new Guid("0000272f-0001-4000-8000-000000000000"), new Guid("0000272f-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000001"), 1309191413760000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000002"), 1309198491648000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000003"), 1309205569536000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000004"), 1309212647424000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000005"), 1309219725312000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000006"), 1309226803200000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000007"), 1309233881088000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002730-0002-4000-8000-000000000008"), 1309240958976000000L, new Guid("00002730-0001-4000-8000-000000000000"), new Guid("00002730-0002-4000-8000-000000000008"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000001"), 1309188759552000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000002"), 1309195837440000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000003"), 1309202915328000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000004"), 1309209993216000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000005"), 1309217071104000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000005"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000006"), 1309224148992000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000007"), 1309231226880000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000008"), 1309238304768000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002731-0002-4000-8000-000000000009"), 1309245382656000000L, new Guid("00002731-0001-4000-8000-000000000000"), new Guid("00002731-0002-4000-8000-000000000009"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000001"), 1309186105344000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000002"), 1309193183232000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000003"), 1309200261120000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000004"), 1309207339008000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000005"), 1309214416896000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000006"), 1309221494784000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000006"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000007"), 1309228572672000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000008"), 1309235650560000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-000000000009"), 1309242728448000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002732-0002-4000-8000-00000000000a"), 1309249806336000000L, new Guid("00002732-0001-4000-8000-000000000000"), new Guid("00002732-0002-4000-8000-00000000000a"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002733-0002-4000-8000-000000000001"), 1309183451136000000L, new Guid("00002733-0001-4000-8000-000000000000"), new Guid("00002733-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002733-0002-4000-8000-000000000002"), 1309190529024000000L, new Guid("00002733-0001-4000-8000-000000000000"), new Guid("00002733-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002733-0002-4000-8000-000000000003"), 1309197606912000000L, new Guid("00002733-0001-4000-8000-000000000000"), new Guid("00002733-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002733-0002-4000-8000-000000000004"), 1309204684800000000L, new Guid("00002733-0001-4000-8000-000000000000"), new Guid("00002733-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002733-0002-4000-8000-000000000005"), 1309211762688000000L, new Guid("00002733-0001-4000-8000-000000000000"), new Guid("00002733-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002733-0002-4000-8000-000000000006"), 1309218840576000000L, new Guid("00002733-0001-4000-8000-000000000000"), new Guid("00002733-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002734-0002-4000-8000-000000000001"), 1309180796928000000L, new Guid("00002734-0001-4000-8000-000000000000"), new Guid("00002734-0002-4000-8000-000000000001"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002734-0002-4000-8000-000000000002"), 1309187874816000000L, new Guid("00002734-0001-4000-8000-000000000000"), new Guid("00002734-0002-4000-8000-000000000002"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002734-0002-4000-8000-000000000003"), 1309194952704000000L, new Guid("00002734-0001-4000-8000-000000000000"), new Guid("00002734-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002734-0002-4000-8000-000000000004"), 1309202030592000000L, new Guid("00002734-0001-4000-8000-000000000000"), new Guid("00002734-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002734-0002-4000-8000-000000000005"), 1309209108480000000L, new Guid("00002734-0001-4000-8000-000000000000"), new Guid("00002734-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002734-0002-4000-8000-000000000006"), 1309216186368000000L, new Guid("00002734-0001-4000-8000-000000000000"), new Guid("00002734-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002734-0002-4000-8000-000000000007"), 1309223264256000000L, new Guid("00002734-0001-4000-8000-000000000000"), new Guid("00002734-0002-4000-8000-000000000007"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000001"), 1309178142720000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000002"), 1309185220608000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000003"), 1309192298496000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000004"), 1309199376384000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000004"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000005"), 1309206454272000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000006"), 1309213532160000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000007"), 1309220610048000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002735-0002-4000-8000-000000000008"), 1309227687936000000L, new Guid("00002735-0001-4000-8000-000000000000"), new Guid("00002735-0002-4000-8000-000000000008"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000001"), 1309175488512000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000002"), 1309182566400000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000003"), 1309189644288000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000004"), 1309196722176000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000005"), 1309203800064000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000005"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000006"), 1309210877952000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000007"), 1309217955840000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000008"), 1309225033728000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002736-0002-4000-8000-000000000009"), 1309232111616000000L, new Guid("00002736-0001-4000-8000-000000000000"), new Guid("00002736-0002-4000-8000-000000000009"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000001"), 1309172834304000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000002"), 1309179912192000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000003"), 1309186990080000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000004"), 1309194067968000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000005"), 1309201145856000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000006"), 1309208223744000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000007"), 1309215301632000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000008"), 1309222379520000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-000000000009"), 1309229457408000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-000000000009"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002737-0002-4000-8000-00000000000a"), 1309236535296000000L, new Guid("00002737-0001-4000-8000-000000000000"), new Guid("00002737-0002-4000-8000-00000000000a"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002738-0002-4000-8000-000000000001"), 1309170180096000000L, new Guid("00002738-0001-4000-8000-000000000000"), new Guid("00002738-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002738-0002-4000-8000-000000000002"), 1309177257984000000L, new Guid("00002738-0001-4000-8000-000000000000"), new Guid("00002738-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002738-0002-4000-8000-000000000003"), 1309184335872000000L, new Guid("00002738-0001-4000-8000-000000000000"), new Guid("00002738-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002738-0002-4000-8000-000000000004"), 1309191413760000000L, new Guid("00002738-0001-4000-8000-000000000000"), new Guid("00002738-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002738-0002-4000-8000-000000000005"), 1309198491648000000L, new Guid("00002738-0001-4000-8000-000000000000"), new Guid("00002738-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002738-0002-4000-8000-000000000006"), 1309205569536000000L, new Guid("00002738-0001-4000-8000-000000000000"), new Guid("00002738-0002-4000-8000-000000000006"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), null },
                { new Guid("00002739-0002-4000-8000-000000000001"), 1309167525888000000L, new Guid("00002739-0001-4000-8000-000000000000"), new Guid("00002739-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002739-0002-4000-8000-000000000002"), 1309174603776000000L, new Guid("00002739-0001-4000-8000-000000000000"), new Guid("00002739-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002739-0002-4000-8000-000000000003"), 1309181681664000000L, new Guid("00002739-0001-4000-8000-000000000000"), new Guid("00002739-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002739-0002-4000-8000-000000000004"), 1309188759552000000L, new Guid("00002739-0001-4000-8000-000000000000"), new Guid("00002739-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002739-0002-4000-8000-000000000005"), 1309195837440000000L, new Guid("00002739-0001-4000-8000-000000000000"), new Guid("00002739-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002739-0002-4000-8000-000000000006"), 1309202915328000000L, new Guid("00002739-0001-4000-8000-000000000000"), new Guid("00002739-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002739-0002-4000-8000-000000000007"), 1309209993216000000L, new Guid("00002739-0001-4000-8000-000000000000"), new Guid("00002739-0002-4000-8000-000000000007"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000001"), 1309164871680000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000002"), 1309171949568000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000003"), 1309179027456000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000004"), 1309186105344000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000004"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000005"), 1309193183232000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000006"), 1309200261120000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000007"), 1309207339008000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273a-0002-4000-8000-000000000008"), 1309214416896000000L, new Guid("0000273a-0001-4000-8000-000000000000"), new Guid("0000273a-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000001"), 1309162217472000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000002"), 1309169295360000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000003"), 1309176373248000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000004"), 1309183451136000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000005"), 1309190529024000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000006"), 1309197606912000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000007"), 1309204684800000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000008"), 1309211762688000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000008"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273b-0002-4000-8000-000000000009"), 1309218840576000000L, new Guid("0000273b-0001-4000-8000-000000000000"), new Guid("0000273b-0002-4000-8000-000000000009"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000001"), 1309159563264000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000002"), 1309166641152000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000003"), 1309173719040000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000004"), 1309180796928000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000005"), 1309187874816000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000005"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000006"), 1309194952704000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000007"), 1309202030592000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000008"), 1309209108480000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-000000000009"), 1309216186368000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-000000000009"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273c-0002-4000-8000-00000000000a"), 1309223264256000000L, new Guid("0000273c-0001-4000-8000-000000000000"), new Guid("0000273c-0002-4000-8000-00000000000a"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273d-0002-4000-8000-000000000001"), 1309156909056000000L, new Guid("0000273d-0001-4000-8000-000000000000"), new Guid("0000273d-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273d-0002-4000-8000-000000000002"), 1309163986944000000L, new Guid("0000273d-0001-4000-8000-000000000000"), new Guid("0000273d-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273d-0002-4000-8000-000000000003"), 1309171064832000000L, new Guid("0000273d-0001-4000-8000-000000000000"), new Guid("0000273d-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273d-0002-4000-8000-000000000004"), 1309178142720000000L, new Guid("0000273d-0001-4000-8000-000000000000"), new Guid("0000273d-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273d-0002-4000-8000-000000000005"), 1309185220608000000L, new Guid("0000273d-0001-4000-8000-000000000000"), new Guid("0000273d-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273d-0002-4000-8000-000000000006"), 1309192298496000000L, new Guid("0000273d-0001-4000-8000-000000000000"), new Guid("0000273d-0002-4000-8000-000000000006"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273e-0002-4000-8000-000000000001"), 1309154254848000000L, new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("0000273e-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273e-0002-4000-8000-000000000002"), 1309161332736000000L, new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("0000273e-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273e-0002-4000-8000-000000000003"), 1309168410624000000L, new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("0000273e-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273e-0002-4000-8000-000000000004"), 1309175488512000000L, new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("0000273e-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273e-0002-4000-8000-000000000005"), 1309182566400000000L, new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("0000273e-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273e-0002-4000-8000-000000000006"), 1309189644288000000L, new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("0000273e-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273e-0002-4000-8000-000000000007"), 1309196722176000000L, new Guid("0000273e-0001-4000-8000-000000000000"), new Guid("0000273e-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000001"), 1309151600640000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000002"), 1309158678528000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000003"), 1309165756416000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000004"), 1309172834304000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000005"), 1309179912192000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000006"), 1309186990080000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000007"), 1309194067968000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000007"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000273f-0002-4000-8000-000000000008"), 1309201145856000000L, new Guid("0000273f-0001-4000-8000-000000000000"), new Guid("0000273f-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000001"), 1309148946432000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000002"), 1309156024320000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000003"), 1309163102208000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000004"), 1309170180096000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000004"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000005"), 1309177257984000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000006"), 1309184335872000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000007"), 1309191413760000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000008"), 1309198491648000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000008"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002740-0002-4000-8000-000000000009"), 1309205569536000000L, new Guid("00002740-0001-4000-8000-000000000000"), new Guid("00002740-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000001"), 1309146292224000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000002"), 1309153370112000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000003"), 1309160448000000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000004"), 1309167525888000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000005"), 1309174603776000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000005"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000006"), 1309181681664000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000007"), 1309188759552000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000008"), 1309195837440000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-000000000009"), 1309202915328000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-000000000009"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002741-0002-4000-8000-00000000000a"), 1309209993216000000L, new Guid("00002741-0001-4000-8000-000000000000"), new Guid("00002741-0002-4000-8000-00000000000a"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002742-0002-4000-8000-000000000001"), 1309143638016000000L, new Guid("00002742-0001-4000-8000-000000000000"), new Guid("00002742-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002742-0002-4000-8000-000000000002"), 1309150715904000000L, new Guid("00002742-0001-4000-8000-000000000000"), new Guid("00002742-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002742-0002-4000-8000-000000000003"), 1309157793792000000L, new Guid("00002742-0001-4000-8000-000000000000"), new Guid("00002742-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002742-0002-4000-8000-000000000004"), 1309164871680000000L, new Guid("00002742-0001-4000-8000-000000000000"), new Guid("00002742-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002742-0002-4000-8000-000000000005"), 1309171949568000000L, new Guid("00002742-0001-4000-8000-000000000000"), new Guid("00002742-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002742-0002-4000-8000-000000000006"), 1309179027456000000L, new Guid("00002742-0001-4000-8000-000000000000"), new Guid("00002742-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002743-0002-4000-8000-000000000001"), 1309140983808000000L, new Guid("00002743-0001-4000-8000-000000000000"), new Guid("00002743-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002743-0002-4000-8000-000000000002"), 1309148061696000000L, new Guid("00002743-0001-4000-8000-000000000000"), new Guid("00002743-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002743-0002-4000-8000-000000000003"), 1309155139584000000L, new Guid("00002743-0001-4000-8000-000000000000"), new Guid("00002743-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002743-0002-4000-8000-000000000004"), 1309162217472000000L, new Guid("00002743-0001-4000-8000-000000000000"), new Guid("00002743-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002743-0002-4000-8000-000000000005"), 1309169295360000000L, new Guid("00002743-0001-4000-8000-000000000000"), new Guid("00002743-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002743-0002-4000-8000-000000000006"), 1309176373248000000L, new Guid("00002743-0001-4000-8000-000000000000"), new Guid("00002743-0002-4000-8000-000000000006"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002743-0002-4000-8000-000000000007"), 1309183451136000000L, new Guid("00002743-0001-4000-8000-000000000000"), new Guid("00002743-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000001"), 1309138329600000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000002"), 1309145407488000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000003"), 1309152485376000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000004"), 1309159563264000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000005"), 1309166641152000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000006"), 1309173719040000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000007"), 1309180796928000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000007"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002744-0002-4000-8000-000000000008"), 1309187874816000000L, new Guid("00002744-0001-4000-8000-000000000000"), new Guid("00002744-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000001"), 1309135675392000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000002"), 1309142753280000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000003"), 1309149831168000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000004"), 1309156909056000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000004"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000005"), 1309163986944000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000006"), 1309171064832000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000007"), 1309178142720000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000008"), 1309185220608000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002745-0002-4000-8000-000000000009"), 1309192298496000000L, new Guid("00002745-0001-4000-8000-000000000000"), new Guid("00002745-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000001"), 1309133021184000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000002"), 1309140099072000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000003"), 1309147176960000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000004"), 1309154254848000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000005"), 1309161332736000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000006"), 1309168410624000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000007"), 1309175488512000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000008"), 1309182566400000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000008"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-000000000009"), 1309189644288000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-000000000009"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002746-0002-4000-8000-00000000000a"), 1309196722176000000L, new Guid("00002746-0001-4000-8000-000000000000"), new Guid("00002746-0002-4000-8000-00000000000a"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002747-0002-4000-8000-000000000001"), 1309130366976000000L, new Guid("00002747-0001-4000-8000-000000000000"), new Guid("00002747-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002747-0002-4000-8000-000000000002"), 1309137444864000000L, new Guid("00002747-0001-4000-8000-000000000000"), new Guid("00002747-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002747-0002-4000-8000-000000000003"), 1309144522752000000L, new Guid("00002747-0001-4000-8000-000000000000"), new Guid("00002747-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002747-0002-4000-8000-000000000004"), 1309151600640000000L, new Guid("00002747-0001-4000-8000-000000000000"), new Guid("00002747-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002747-0002-4000-8000-000000000005"), 1309158678528000000L, new Guid("00002747-0001-4000-8000-000000000000"), new Guid("00002747-0002-4000-8000-000000000005"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002747-0002-4000-8000-000000000006"), 1309165756416000000L, new Guid("00002747-0001-4000-8000-000000000000"), new Guid("00002747-0002-4000-8000-000000000006"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002748-0002-4000-8000-000000000001"), 1309127712768000000L, new Guid("00002748-0001-4000-8000-000000000000"), new Guid("00002748-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002748-0002-4000-8000-000000000002"), 1309134790656000000L, new Guid("00002748-0001-4000-8000-000000000000"), new Guid("00002748-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002748-0002-4000-8000-000000000003"), 1309141868544000000L, new Guid("00002748-0001-4000-8000-000000000000"), new Guid("00002748-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002748-0002-4000-8000-000000000004"), 1309148946432000000L, new Guid("00002748-0001-4000-8000-000000000000"), new Guid("00002748-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002748-0002-4000-8000-000000000005"), 1309156024320000000L, new Guid("00002748-0001-4000-8000-000000000000"), new Guid("00002748-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002748-0002-4000-8000-000000000006"), 1309163102208000000L, new Guid("00002748-0001-4000-8000-000000000000"), new Guid("00002748-0002-4000-8000-000000000006"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002748-0002-4000-8000-000000000007"), 1309170180096000000L, new Guid("00002748-0001-4000-8000-000000000000"), new Guid("00002748-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000001"), 1309125058560000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000002"), 1309132136448000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000003"), 1309139214336000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000004"), 1309146292224000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000005"), 1309153370112000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000006"), 1309160448000000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000007"), 1309167525888000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000007"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("00002749-0002-4000-8000-000000000008"), 1309174603776000000L, new Guid("00002749-0001-4000-8000-000000000000"), new Guid("00002749-0002-4000-8000-000000000008"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000001"), 1309122404352000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000002"), 1309129482240000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000003"), 1309136560128000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000004"), 1309143638016000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000004"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000005"), 1309150715904000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000005"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000006"), 1309157793792000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000007"), 1309164871680000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000007"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000008"), 1309171949568000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000008"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274a-0002-4000-8000-000000000009"), 1309179027456000000L, new Guid("0000274a-0001-4000-8000-000000000000"), new Guid("0000274a-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000001"), 1309119750144000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000002"), 1309126828032000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000002"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000003"), 1309133905920000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000003"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000004"), 1309140983808000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000004"), 3, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000005"), 1309148061696000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000005"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000006"), 1309155139584000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000007"), 1309162217472000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000007"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000008"), 1309169295360000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000008"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-000000000009"), 1309176373248000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-000000000009"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274b-0002-4000-8000-00000000000a"), 1309183451136000000L, new Guid("0000274b-0001-4000-8000-000000000000"), new Guid("0000274b-0002-4000-8000-00000000000a"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274c-0002-4000-8000-000000000001"), 1309117095936000000L, new Guid("0000274c-0001-4000-8000-000000000000"), new Guid("0000274c-0002-4000-8000-000000000001"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274c-0002-4000-8000-000000000002"), 1309124173824000000L, new Guid("0000274c-0001-4000-8000-000000000000"), new Guid("0000274c-0002-4000-8000-000000000002"), 4, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274c-0002-4000-8000-000000000003"), 1309131251712000000L, new Guid("0000274c-0001-4000-8000-000000000000"), new Guid("0000274c-0002-4000-8000-000000000003"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274c-0002-4000-8000-000000000004"), 1309138329600000000L, new Guid("0000274c-0001-4000-8000-000000000000"), new Guid("0000274c-0002-4000-8000-000000000004"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274c-0002-4000-8000-000000000005"), 1309145407488000000L, new Guid("0000274c-0001-4000-8000-000000000000"), new Guid("0000274c-0002-4000-8000-000000000005"), 2, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null },
                { new Guid("0000274c-0002-4000-8000-000000000006"), 1309152485376000000L, new Guid("0000274c-0001-4000-8000-000000000000"), new Guid("0000274c-0002-4000-8000-000000000006"), 5, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), null }
            });

        migrationBuilder.InsertData(
            table: "ProductReviews",
            columns: new[] { "Id", "AuthorName", "CreatedOn", "ProductId", "Rating", "Status", "TenantId", "Text", "UserId" },
            values: new object[,]
            {
                { new Guid("00002711-0003-4000-8000-000000000001"), "Emma Fischer", 1309273694208000000L, new Guid("00002711-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "My morning coffee tastes better from these, and I know that makes no sense.", null },
                { new Guid("00002711-0003-4000-8000-000000000002"), "Liam de Vries", 1309280772096000000L, new Guid("00002711-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Beautiful glaze. They get warm, so hold them by the rim when the tea is fresh.", null },
                { new Guid("00002711-0003-4000-8000-000000000003"), "Sofia Rossi", 1309287849984000000L, new Guid("00002711-0001-4000-8000-000000000000"), 5, 0, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The jar alone is worth it. My beans have never looked this good.", null },
                { new Guid("00002712-0003-4000-8000-000000000001"), "Noah Lindqvist", 1309271040000000000L, new Guid("00002712-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "I bought one to try and six the week after.", null },
                { new Guid("00002712-0003-4000-8000-000000000002"), "Maya Patel", 1309278117888000000L, new Guid("00002712-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Light, and it doesn't drip. That is all I ask of a mug.", null },
                { new Guid("00002712-0003-4000-8000-000000000003"), "Lucas Moreau", 1309285195776000000L, new Guid("00002712-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "I'd love it in a dark color too.", null },
                { new Guid("00002713-0003-4000-8000-000000000001"), "Hannah Berg", 1309268385792000000L, new Guid("00002713-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Even leftovers look like a restaurant.", null },
                { new Guid("00002713-0003-4000-8000-000000000002"), "Omar Haddad", 1309275463680000000L, new Guid("00002713-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Heavy enough to feel solid, and they stack neatly.", null },
                { new Guid("00002713-0003-4000-8000-000000000003"), "Chloe Martin", 1309282541568000000L, new Guid("00002713-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Two are darker than the others. I like it, but you should know.", null },
                { new Guid("00002714-0003-4000-8000-000000000001"), "Daniel Novak", 1309265731584000000L, new Guid("00002714-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Faster than my electric one, and far nicer to look at.", null },
                { new Guid("00002714-0003-4000-8000-000000000002"), "Leila Karimi", 1309272809472000000L, new Guid("00002714-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The whistle means business. The neighbors know when I have tea.", null },
                { new Guid("00002714-0003-4000-8000-000000000003"), "Oscar Nielsen", 1309279887360000000L, new Guid("00002714-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Three years with my first one, now one for my sister.", null },
                { new Guid("00002715-0003-4000-8000-000000000001"), "Grace Chen", 1309263077376000000L, new Guid("00002715-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "I finally understand why people talk about knives.", null },
                { new Guid("00002715-0003-4000-8000-000000000002"), "Mateo Alvarez", 1309270155264000000L, new Guid("00002715-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The roll makes it a present nobody needs to wrap.", null },
                { new Guid("00002715-0003-4000-8000-000000000003"), "Ines Costa", 1309277233152000000L, new Guid("00002715-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Superb, but do dry them at once. Mine got a spot on the first day.", null },
                { new Guid("00002716-0003-4000-8000-000000000001"), "Jonas Weber", 1309260423168000000L, new Guid("00002716-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Small, cheerful, and always the first thing guests pick up.", null },
                { new Guid("00002716-0003-4000-8000-000000000002"), "Priya Nair", 1309267501056000000L, new Guid("00002716-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "A bit smaller than I thought, perfect for olives.", null },
                { new Guid("00002716-0003-4000-8000-000000000003"), "Tom Baker", 1309274578944000000L, new Guid("00002716-0001-4000-8000-000000000000"), 5, 0, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The blue one is my cereal bowl now.", null },
                { new Guid("00002717-0003-4000-8000-000000000001"), "Freja Holm", 1309257768960000000L, new Guid("00002717-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Too pretty to cut on. I cut on it every day anyway.", null },
                { new Guid("00002717-0003-4000-8000-000000000002"), "Yusuf Demir", 1309264846848000000L, new Guid("00002717-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Arrived oiled and wrapped in paper. Lovely touch.", null },
                { new Guid("00002717-0003-4000-8000-000000000003"), "Elena Popova", 1309271924736000000L, new Guid("00002717-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Heavier than it looks, which I ended up liking.", null },
                { new Guid("00002718-0003-4000-8000-000000000001"), "Max Jansen", 1309255114752000000L, new Guid("00002718-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "No more fluff on the wine glasses.", null },
                { new Guid("00002718-0003-4000-8000-000000000002"), "Aisha Khan", 1309262192640000000L, new Guid("00002718-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Stiff at first. After three washes they are perfect.", null },
                { new Guid("00002718-0003-4000-8000-000000000003"), "Emma Fischer", 1309269270528000000L, new Guid("00002718-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The green is exactly the green in the picture.", null },
                { new Guid("00002719-0003-4000-8000-000000000001"), "Liam de Vries", 1309252460544000000L, new Guid("00002719-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Replaced a machine four times the price.", null },
                { new Guid("00002719-0003-4000-8000-000000000002"), "Sofia Rossi", 1309259538432000000L, new Guid("00002719-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The steel filter rinses clean in seconds.", null },
                { new Guid("00002719-0003-4000-8000-000000000003"), "Noah Lindqvist", 1309266616320000000L, new Guid("00002719-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "A little fine coffee gets through. I don't mind it.", null },
                { new Guid("0000271a-0003-4000-8000-000000000001"), "Maya Patel", 1309249806336000000L, new Guid("0000271a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Best crust I have ever had on a potato.", null },
                { new Guid("0000271a-0003-4000-8000-000000000002"), "Lucas Moreau", 1309256884224000000L, new Guid("0000271a-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "It is heavy. That is the point, but it is heavy.", null },
                { new Guid("0000271a-0003-4000-8000-000000000003"), "Hannah Berg", 1309263962112000000L, new Guid("0000271a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Eggs slide right off after a month of use.", null },
                { new Guid("0000271b-0003-4000-8000-000000000001"), "Omar Haddad", 1309247152128000000L, new Guid("0000271b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Three over our table, and dinner takes an hour longer now.", null },
                { new Guid("0000271b-0003-4000-8000-000000000002"), "Chloe Martin", 1309254230016000000L, new Guid("0000271b-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Lovely light. The ceiling cup is a bit fiddly to fit.", null },
                { new Guid("0000271b-0003-4000-8000-000000000003"), "Daniel Novak", 1309261307904000000L, new Guid("0000271b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Looks much more expensive than it was.", null },
                { new Guid("0000271c-0003-4000-8000-000000000001"), "Leila Karimi", 1309244497920000000L, new Guid("0000271c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The lowest level is perfect beside a cradle.", null },
                { new Guid("0000271c-0003-4000-8000-000000000002"), "Oscar Nielsen", 1309251575808000000L, new Guid("0000271c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Took two minutes to put together, no tools.", null },
                { new Guid("0000271c-0003-4000-8000-000000000003"), "Grace Chen", 1309258653696000000L, new Guid("0000271c-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The cable could be half a metre longer.", null },
                { new Guid("0000271d-0003-4000-8000-000000000001"), "Mateo Alvarez", 1309241843712000000L, new Guid("0000271d-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "My reading corner finally is one.", null },
                { new Guid("0000271d-0003-4000-8000-000000000002"), "Ines Costa", 1309248921600000000L, new Guid("0000271d-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Very solid. The gray is warmer than I expected.", null },
                { new Guid("0000271d-0003-4000-8000-000000000003"), "Jonas Weber", 1309255999488000000L, new Guid("0000271d-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The foot switch is a small stroke of genius.", null },
                { new Guid("0000271e-0003-4000-8000-000000000001"), "Priya Nair", 1309239189504000000L, new Guid("0000271e-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Simple and good. It does what it should.", null },
                { new Guid("0000271e-0003-4000-8000-000000000002"), "Tom Baker", 1309246267392000000L, new Guid("0000271e-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Two of them in our hall, and it looks planned now.", null },
                { new Guid("0000271e-0003-4000-8000-000000000003"), "Freja Holm", 1309253345280000000L, new Guid("0000271e-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Slightly greener than on my screen.", null },
                { new Guid("0000271f-0003-4000-8000-000000000001"), "Yusuf Demir", 1309236535296000000L, new Guid("0000271f-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The biggest change to our bedroom for the smallest price.", null },
                { new Guid("0000271f-0003-4000-8000-000000000002"), "Elena Popova", 1309243613184000000L, new Guid("0000271f-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Delicate to unfold, so take your time.", null },
                { new Guid("0000271f-0003-4000-8000-000000000003"), "Max Jansen", 1309250691072000000L, new Guid("0000271f-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Guests think it came from a design shop.", null },
                { new Guid("00002720-0003-4000-8000-000000000001"), "Aisha Khan", 1309233881088000000L, new Guid("00002720-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Flattering light, which is all a mirror needs.", null },
                { new Guid("00002720-0003-4000-8000-000000000002"), "Emma Fischer", 1309240958976000000L, new Guid("00002720-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The electrician asked where we got them.", null },
                { new Guid("00002720-0003-4000-8000-000000000003"), "Liam de Vries", 1309248036864000000L, new Guid("00002720-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Check the size of your wall box first.", null },
                { new Guid("00002721-0003-4000-8000-000000000001"), "Sofia Rossi", 1309231226880000000L, new Guid("00002721-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "It has been to the garden, the bath and a camping trip.", null },
                { new Guid("00002721-0003-4000-8000-000000000002"), "Noah Lindqvist", 1309238304768000000L, new Guid("00002721-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Eleven hours, not twelve. Still impressive.", null },
                { new Guid("00002721-0003-4000-8000-000000000003"), "Maya Patel", 1309245382656000000L, new Guid("00002721-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Restaurant feeling on our tiny balcony.", null },
                { new Guid("00002722-0003-4000-8000-000000000001"), "Lucas Moreau", 1309228572672000000L, new Guid("00002722-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Carried it every day for four months, and it only got better.", null },
                { new Guid("00002722-0003-4000-8000-000000000002"), "Hannah Berg", 1309235650560000000L, new Guid("00002722-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Someone asks about it once a week.", null },
                { new Guid("00002722-0003-4000-8000-000000000003"), "Omar Haddad", 1309242728448000000L, new Guid("00002722-0001-4000-8000-000000000000"), 4, 0, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Stiff at first. Give it two weeks.", null },
                { new Guid("00002723-0003-4000-8000-000000000001"), "Chloe Martin", 1309225918464000000L, new Guid("00002723-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "An hour in the rain, and my laptop was bone dry.", null },
                { new Guid("00002723-0003-4000-8000-000000000002"), "Daniel Novak", 1309232996352000000L, new Guid("00002723-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "It looks better now than when it arrived.", null },
                { new Guid("00002723-0003-4000-8000-000000000003"), "Leila Karimi", 1309240074240000000L, new Guid("00002723-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Smells of wax for a week. Then it doesn't.", null },
                { new Guid("00002724-0003-4000-8000-000000000001"), "Oscar Nielsen", 1309223264256000000L, new Guid("00002724-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Light and clever. The black collects cat hair.", null },
                { new Guid("00002724-0003-4000-8000-000000000002"), "Grace Chen", 1309230342144000000L, new Guid("00002724-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The pocket for cables changed my mornings.", null },
                { new Guid("00002724-0003-4000-8000-000000000003"), "Mateo Alvarez", 1309237420032000000L, new Guid("00002724-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Room for a laptop and lunch, not for gym shoes.", null },
                { new Guid("00002725-0003-4000-8000-000000000001"), "Ines Costa", 1309220610048000000L, new Guid("00002725-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Four years of Saturdays and not one broken seam.", null },
                { new Guid("00002725-0003-4000-8000-000000000002"), "Jonas Weber", 1309227687936000000L, new Guid("00002725-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Jute loses a few hairs in the beginning.", null },
                { new Guid("00002725-0003-4000-8000-000000000003"), "Priya Nair", 1309234765824000000L, new Guid("00002725-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Stands in the car without falling over. Finally.", null },
                { new Guid("00002726-0003-4000-8000-000000000001"), "Tom Baker", 1309217955840000000L, new Guid("00002726-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "I sold two bigger bags after this one.", null },
                { new Guid("00002726-0003-4000-8000-000000000002"), "Freja Holm", 1309225033728000000L, new Guid("00002726-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The magnet is strong but doesn't bother my cards.", null },
                { new Guid("00002726-0003-4000-8000-000000000003"), "Yusuf Demir", 1309232111616000000L, new Guid("00002726-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "A large phone fits, just.", null },
                { new Guid("00002727-0003-4000-8000-000000000001"), "Elena Popova", 1309215301632000000L, new Guid("00002727-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Three trips, and the zipper runs like the first day.", null },
                { new Guid("00002727-0003-4000-8000-000000000002"), "Max Jansen", 1309222379520000000L, new Guid("00002727-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Sand shows dirt, but it wipes off.", null },
                { new Guid("00002727-0003-4000-8000-000000000003"), "Aisha Khan", 1309229457408000000L, new Guid("00002727-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "It fits under the seat if you don't overpack.", null },
                { new Guid("00002728-0003-4000-8000-000000000001"), "Emma Fischer", 1309212647424000000L, new Guid("00002728-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "A shampoo bottle leaked, and nothing outside knew.", null },
                { new Guid("00002728-0003-4000-8000-000000000002"), "Liam de Vries", 1309219725312000000L, new Guid("00002728-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Bigger than I expected, in a good way.", null },
                { new Guid("00002728-0003-4000-8000-000000000003"), "Sofia Rossi", 1309226803200000000L, new Guid("00002728-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "A present for my brother. He uses it, which says a lot.", null },
                { new Guid("00002729-0003-4000-8000-000000000001"), "Noah Lindqvist", 1309209993216000000L, new Guid("00002729-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "I kill everything. This one has a baby aloe now.", null },
                { new Guid("00002729-0003-4000-8000-000000000002"), "Maya Patel", 1309217071104000000L, new Guid("00002729-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Well packed. Two leaves were bent, and they recovered.", null },
                { new Guid("00002729-0003-4000-8000-000000000003"), "Lucas Moreau", 1309224148992000000L, new Guid("00002729-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The pot is as nice as the plant.", null },
                { new Guid("0000272a-0003-4000-8000-000000000001"), "Hannah Berg", 1309207339008000000L, new Guid("0000272a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "One branch in it and the room is finished.", null },
                { new Guid("0000272a-0003-4000-8000-000000000002"), "Omar Haddad", 1309214416896000000L, new Guid("0000272a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Heavy, so the cat can't tip it.", null },
                { new Guid("0000272a-0003-4000-8000-000000000003"), "Chloe Martin", 1309221494784000000L, new Guid("0000272a-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The neck is narrow. Think branches, not bouquets.", null },
                { new Guid("0000272b-0003-4000-8000-000000000001"), "Daniel Novak", 1309204684800000000L, new Guid("0000272b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Smells like a cabin, not like a perfume shop.", null },
                { new Guid("0000272b-0003-4000-8000-000000000002"), "Leila Karimi", 1309211762688000000L, new Guid("0000272b-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Subtle. If you like strong candles, take two.", null },
                { new Guid("0000272b-0003-4000-8000-000000000003"), "Oscar Nielsen", 1309218840576000000L, new Guid("0000272b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "I drink water from the old ones.", null },
                { new Guid("0000272c-0003-4000-8000-000000000001"), "Grace Chen", 1309202030592000000L, new Guid("0000272c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Flowered in June. I nearly cried.", null },
                { new Guid("0000272c-0003-4000-8000-000000000002"), "Mateo Alvarez", 1309209108480000000L, new Guid("0000272c-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Tiny! Read the size.", null },
                { new Guid("0000272c-0003-4000-8000-000000000003"), "Ines Costa", 1309216186368000000L, new Guid("0000272c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Three on the windowsill, and no complaints from any of them.", null },
                { new Guid("0000272d-0003-4000-8000-000000000001"), "Jonas Weber", 1309199376384000000L, new Guid("0000272d-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "One daisy each, and the table is set.", null },
                { new Guid("0000272d-0003-4000-8000-000000000002"), "Priya Nair", 1309206454272000000L, new Guid("0000272d-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The wood feels like silk.", null },
                { new Guid("0000272d-0003-4000-8000-000000000003"), "Tom Baker", 1309213532160000000L, new Guid("0000272d-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Slim, so mind your elbows.", null },
                { new Guid("0000272e-0003-4000-8000-000000000001"), "Freja Holm", 1309196722176000000L, new Guid("0000272e-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "We own one sofa and now need two throws.", null },
                { new Guid("0000272e-0003-4000-8000-000000000002"), "Yusuf Demir", 1309203800064000000L, new Guid("0000272e-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Warm without being heavy on you.", null },
                { new Guid("0000272e-0003-4000-8000-000000000003"), "Elena Popova", 1309210877952000000L, new Guid("0000272e-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "A little scratchy on bare arms in the first week.", null },
                { new Guid("0000272f-0003-4000-8000-000000000001"), "Max Jansen", 1309194067968000000L, new Guid("0000272f-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The color brings our gray sofa to life.", null },
                { new Guid("0000272f-0003-4000-8000-000000000002"), "Aisha Khan", 1309201145856000000L, new Guid("0000272f-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Plump! One is enough on a chair.", null },
                { new Guid("0000272f-0003-4000-8000-000000000003"), "Emma Fischer", 1309208223744000000L, new Guid("0000272f-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Washed it twice, and it still looks new.", null },
                { new Guid("00002730-0003-4000-8000-000000000001"), "Liam de Vries", 1309191413760000000L, new Guid("00002730-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "It makes our hall twice as big.", null },
                { new Guid("00002730-0003-4000-8000-000000000002"), "Sofia Rossi", 1309198491648000000L, new Guid("00002730-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "One screw, one minute, straight.", null },
                { new Guid("00002730-0003-4000-8000-000000000003"), "Noah Lindqvist", 1309205569536000000L, new Guid("00002730-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The box is enormous. The mirror is fine.", null },
                { new Guid("00002731-0003-4000-8000-000000000001"), "Maya Patel", 1309188759552000000L, new Guid("00002731-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "All the toys disappear in ten seconds.", null },
                { new Guid("00002731-0003-4000-8000-000000000002"), "Lucas Moreau", 1309195837440000000L, new Guid("00002731-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Smells of hay for a week, which I liked.", null },
                { new Guid("00002731-0003-4000-8000-000000000003"), "Hannah Berg", 1309202915328000000L, new Guid("00002731-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Strong handles. I carry firewood in it.", null },
                { new Guid("00002732-0003-4000-8000-000000000001"), "Omar Haddad", 1309186105344000000L, new Guid("00002732-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Silent. Really silent.", null },
                { new Guid("00002732-0003-4000-8000-000000000002"), "Chloe Martin", 1309193183232000000L, new Guid("00002732-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "I'd like one more size, a bigger one.", null },
                { new Guid("00002732-0003-4000-8000-000000000003"), "Daniel Novak", 1309200261120000000L, new Guid("00002732-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "It hangs in the nursery, where it matters.", null },
                { new Guid("00002733-0003-4000-8000-000000000001"), "Leila Karimi", 1309183451136000000L, new Guid("00002733-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Nobody in this house can say they didn't see the time.", null },
                { new Guid("00002733-0003-4000-8000-000000000002"), "Oscar Nielsen", 1309190529024000000L, new Guid("00002733-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "You hear it a little at night.", null },
                { new Guid("00002733-0003-4000-8000-000000000003"), "Grace Chen", 1309197606912000000L, new Guid("00002733-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The red hand makes it.", null },
                { new Guid("00002734-0003-4000-8000-000000000001"), "Mateo Alvarez", 1309180796928000000L, new Guid("00002734-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "My teenager gets up. Enough said.", null },
                { new Guid("00002734-0003-4000-8000-000000000002"), "Ines Costa", 1309187874816000000L, new Guid("00002734-0001-4000-8000-000000000000"), 3, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Handsome, but it ticks. Not for light sleepers.", null },
                { new Guid("00002734-0003-4000-8000-000000000003"), "Jonas Weber", 1309194952704000000L, new Guid("00002734-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The phone sleeps in the kitchen now, and so I sleep.", null },
                { new Guid("00002735-0003-4000-8000-000000000001"), "Priya Nair", 1309178142720000000L, new Guid("00002735-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Forgot it in a hot car. The water was still cold.", null },
                { new Guid("00002735-0003-4000-8000-000000000002"), "Tom Baker", 1309185220608000000L, new Guid("00002735-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Dropped it twice. It has a dent and a story.", null },
                { new Guid("00002735-0003-4000-8000-000000000003"), "Freja Holm", 1309192298496000000L, new Guid("00002735-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The cap squeaks a little when it's new.", null },
                { new Guid("00002736-0003-4000-8000-000000000001"), "Yusuf Demir", 1309175488512000000L, new Guid("00002736-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "My sixth. That's the review.", null },
                { new Guid("00002736-0003-4000-8000-000000000002"), "Elena Popova", 1309182566400000000L, new Guid("00002736-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Great paper. I'd pay more for a pen loop.", null },
                { new Guid("00002736-0003-4000-8000-000000000003"), "Max Jansen", 1309189644288000000L, new Guid("00002736-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Fountain pen, no bleeding at all.", null },
                { new Guid("00002737-0003-4000-8000-000000000001"), "Aisha Khan", 1309172834304000000L, new Guid("00002737-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "People steal pens. Nobody dares with this one.", null },
                { new Guid("00002737-0003-4000-8000-000000000002"), "Emma Fischer", 1309179912192000000L, new Guid("00002737-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The weight is perfect.", null },
                { new Guid("00002737-0003-4000-8000-000000000003"), "Liam de Vries", 1309186990080000000L, new Guid("00002737-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "Smells of brass on your fingers in the first days.", null },
                { new Guid("00002738-0003-4000-8000-000000000001"), "Sofia Rossi", 1309170180096000000L, new Guid("00002738-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "My desk stopped being cold.", null },
                { new Guid("00002738-0003-4000-8000-000000000002"), "Noah Lindqvist", 1309177257984000000L, new Guid("00002738-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "A lint roller helps in the first week.", null },
                { new Guid("00002738-0003-4000-8000-000000000003"), "Maya Patel", 1309184335872000000L, new Guid("00002738-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1"), "The keyboard sounds like it costs twice as much.", null },
                { new Guid("00002739-0003-4000-8000-000000000001"), "Lucas Moreau", 1309167525888000000L, new Guid("00002739-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Fourteen kilos for four days, and no sore shoulders.", null },
                { new Guid("00002739-0003-4000-8000-000000000002"), "Hannah Berg", 1309174603776000000L, new Guid("00002739-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The front zipper saves me from unpacking everything for one sock.", null },
                { new Guid("00002739-0003-4000-8000-000000000003"), "Omar Haddad", 1309181681664000000L, new Guid("00002739-0001-4000-8000-000000000000"), 4, 0, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Excellent. The lid pocket could be bigger.", null },
                { new Guid("0000273a-0003-4000-8000-000000000001"), "Chloe Martin", 1309164871680000000L, new Guid("0000273a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "My work bag on weekdays, my hiking bag on weekends.", null },
                { new Guid("0000273a-0003-4000-8000-000000000002"), "Daniel Novak", 1309171949568000000L, new Guid("0000273a-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The side pockets are tight with big bottles.", null },
                { new Guid("0000273a-0003-4000-8000-000000000003"), "Leila Karimi", 1309179027456000000L, new Guid("0000273a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Weighs nothing and holds everything.", null },
                { new Guid("0000273b-0003-4000-8000-000000000001"), "Oscar Nielsen", 1309162217472000000L, new Guid("0000273b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Capsized. My lunch was fine. I was not.", null },
                { new Guid("0000273b-0003-4000-8000-000000000002"), "Grace Chen", 1309169295360000000L, new Guid("0000273b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Also the best beach bag there is.", null },
                { new Guid("0000273b-0003-4000-8000-000000000003"), "Mateo Alvarez", 1309176373248000000L, new Guid("0000273b-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Bright yellow means yellow.", null },
                { new Guid("0000273c-0003-4000-8000-000000000001"), "Ines Costa", 1309159563264000000L, new Guid("0000273c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Thirty kilometres and I forgot I was wearing it.", null },
                { new Guid("0000273c-0003-4000-8000-000000000002"), "Jonas Weber", 1309166641152000000L, new Guid("0000273c-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Take a size up if you're between two.", null },
                { new Guid("0000273c-0003-4000-8000-000000000003"), "Priya Nair", 1309173719040000000L, new Guid("0000273c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The flasks don't taste of plastic.", null },
                { new Guid("0000273d-0003-4000-8000-000000000001"), "Tom Baker", 1309156909056000000L, new Guid("0000273d-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Dog treats, keys, phone. Perfect.", null },
                { new Guid("0000273d-0003-4000-8000-000000000002"), "Freja Holm", 1309163986944000000L, new Guid("0000273d-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Snug fit for a large phone.", null },
                { new Guid("0000273d-0003-4000-8000-000000000003"), "Yusuf Demir", 1309171064832000000L, new Guid("0000273d-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "I wear it in the city as well.", null },
                { new Guid("0000273e-0003-4000-8000-000000000001"), "Elena Popova", 1309154254848000000L, new Guid("0000273e-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "A night of wind on the coast, and we slept.", null },
                { new Guid("0000273e-0003-4000-8000-000000000002"), "Max Jansen", 1309161332736000000L, new Guid("0000273e-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Four minutes is true. The second time.", null },
                { new Guid("0000273e-0003-4000-8000-000000000003"), "Aisha Khan", 1309168410624000000L, new Guid("0000273e-0001-4000-8000-000000000000"), 4, 0, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Great tent. The bag it comes in is a tight fit.", null },
                { new Guid("0000273f-0003-4000-8000-000000000001"), "Emma Fischer", 1309151600640000000L, new Guid("0000273f-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Frost on the tent, warm feet inside.", null },
                { new Guid("0000273f-0003-4000-8000-000000000002"), "Liam de Vries", 1309158678528000000L, new Guid("0000273f-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Roomy for a mummy bag, and I'm broad.", null },
                { new Guid("0000273f-0003-4000-8000-000000000003"), "Sofia Rossi", 1309165756416000000L, new Guid("0000273f-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "I didn't believe the packed size. It's true.", null },
                { new Guid("00002740-0003-4000-8000-000000000001"), "Noah Lindqvist", 1309148946432000000L, new Guid("00002740-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "I sleep on my side, and I slept.", null },
                { new Guid("00002740-0003-4000-8000-000000000002"), "Maya Patel", 1309156024320000000L, new Guid("00002740-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Twelve breaths if you have lungs. Sixteen for me.", null },
                { new Guid("00002740-0003-4000-8000-000000000003"), "Lucas Moreau", 1309163102208000000L, new Guid("00002740-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Quiet, which my tent partner appreciates.", null },
                { new Guid("00002741-0003-4000-8000-000000000001"), "Hannah Berg", 1309146292224000000L, new Guid("00002741-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "It has moved into our kitchen for power cuts.", null },
                { new Guid("00002741-0003-4000-8000-000000000002"), "Omar Haddad", 1309153370112000000L, new Guid("00002741-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "A whole week on one charge.", null },
                { new Guid("00002741-0003-4000-8000-000000000003"), "Chloe Martin", 1309160448000000000L, new Guid("00002741-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The magnet at the bottom is a nice surprise.", null },
                { new Guid("00002742-0003-4000-8000-000000000001"), "Daniel Novak", 1309143638016000000L, new Guid("00002742-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Ran home in the dark, saw every root.", null },
                { new Guid("00002742-0003-4000-8000-000000000002"), "Leila Karimi", 1309150715904000000L, new Guid("00002742-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The strap needs a wash after summer, and it survives it.", null },
                { new Guid("00002742-0003-4000-8000-000000000003"), "Oscar Nielsen", 1309157793792000000L, new Guid("00002742-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "One button! Thank you.", null },
                { new Guid("00002743-0003-4000-8000-000000000001"), "Grace Chen", 1309140983808000000L, new Guid("00002743-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Everyone laughs until they've sat in it.", null },
                { new Guid("00002743-0003-4000-8000-000000000002"), "Mateo Alvarez", 1309148061696000000L, new Guid("00002743-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Low, so getting up is a small exercise.", null },
                { new Guid("00002743-0003-4000-8000-000000000003"), "Ines Costa", 1309155139584000000L, new Guid("00002743-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "It comes to every concert in the park.", null },
                { new Guid("00002744-0003-4000-8000-000000000001"), "Jonas Weber", 1309138329600000000L, new Guid("00002744-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Coffee at sunrise in three minutes.", null },
                { new Guid("00002744-0003-4000-8000-000000000002"), "Priya Nair", 1309145407488000000L, new Guid("00002744-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "In strong wind, find a rock.", null },
                { new Guid("00002744-0003-4000-8000-000000000003"), "Tom Baker", 1309152485376000000L, new Guid("00002744-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Smaller than my egg.", null },
                { new Guid("00002745-0003-4000-8000-000000000001"), "Freja Holm", 1309135675392000000L, new Guid("00002745-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Two years of noodles, and it looks proud.", null },
                { new Guid("00002745-0003-4000-8000-000000000002"), "Yusuf Demir", 1309142753280000000L, new Guid("00002745-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Food sticks if you don't stir. Stir.", null },
                { new Guid("00002745-0003-4000-8000-000000000003"), "Elena Popova", 1309149831168000000L, new Guid("00002745-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The stove and the gas fit inside. Brilliant.", null },
                { new Guid("00002746-0003-4000-8000-000000000001"), "Max Jansen", 1309133021184000000L, new Guid("00002746-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Dropped it off a cliff. Went down, got it, drank from it.", null },
                { new Guid("00002746-0003-4000-8000-000000000002"), "Aisha Khan", 1309140099072000000L, new Guid("00002746-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The rim gets hot over a fire. Of course it does.", null },
                { new Guid("00002746-0003-4000-8000-000000000003"), "Emma Fischer", 1309147176960000000L, new Guid("00002746-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Four, one for each of us, all chipped by now.", null },
                { new Guid("00002747-0003-4000-8000-000000000001"), "Liam de Vries", 1309130366976000000L, new Guid("00002747-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Burned my tongue at 2,600 metres. Happily.", null },
                { new Guid("00002747-0003-4000-8000-000000000002"), "Sofia Rossi", 1309137444864000000L, new Guid("00002747-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Not the lightest, but nothing keeps tea like it.", null },
                { new Guid("00002747-0003-4000-8000-000000000003"), "Noah Lindqvist", 1309144522752000000L, new Guid("00002747-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The cap doesn't leak, even lying down.", null },
                { new Guid("00002748-0003-4000-8000-000000000001"), "Maya Patel", 1309127712768000000L, new Guid("00002748-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Two days of Norway. Dry.", null },
                { new Guid("00002748-0003-4000-8000-000000000002"), "Lucas Moreau", 1309134790656000000L, new Guid("00002748-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Packs into its own pocket, which lives in my bag.", null },
                { new Guid("00002748-0003-4000-8000-000000000003"), "Hannah Berg", 1309141868544000000L, new Guid("00002748-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Rustles a little. All of them do.", null },
                { new Guid("00002749-0003-4000-8000-000000000001"), "Omar Haddad", 1309125058560000000L, new Guid("00002749-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "My knees wrote this review.", null },
                { new Guid("00002749-0003-4000-8000-000000000002"), "Chloe Martin", 1309132136448000000L, new Guid("00002749-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "The straps are a bit stiff at first.", null },
                { new Guid("00002749-0003-4000-8000-000000000003"), "Daniel Novak", 1309139214336000000L, new Guid("00002749-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Click, click, and they're in the bag.", null },
                { new Guid("0000274a-0003-4000-8000-000000000001"), "Leila Karimi", 1309122404352000000L, new Guid("0000274a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "I sleep in it. No shame.", null },
                { new Guid("0000274a-0003-4000-8000-000000000002"), "Oscar Nielsen", 1309129482240000000L, new Guid("0000274a-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Fits my big head and my daughter's small one.", null },
                { new Guid("0000274a-0003-4000-8000-000000000003"), "Grace Chen", 1309136560128000000L, new Guid("0000274a-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Wash it cold. I know why I say that.", null },
                { new Guid("0000274b-0003-4000-8000-000000000001"), "Mateo Alvarez", 1309119750144000000L, new Guid("0000274b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "New boots, 20 kilometres, no blister.", null },
                { new Guid("0000274b-0003-4000-8000-000000000002"), "Ines Costa", 1309126828032000000L, new Guid("0000274b-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "They did replace my old pair. No questions.", null },
                { new Guid("0000274b-0003-4000-8000-000000000003"), "Jonas Weber", 1309133905920000000L, new Guid("0000274b-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Warm. Take the thin ones for August.", null },
                { new Guid("0000274c-0003-4000-8000-000000000001"), "Priya Nair", 1309117095936000000L, new Guid("0000274c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Taught my son to use it. He taught his class.", null },
                { new Guid("0000274c-0003-4000-8000-000000000002"), "Tom Baker", 1309124173824000000L, new Guid("0000274c-0001-4000-8000-000000000000"), 4, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Small numbers. Bring your glasses.", null },
                { new Guid("0000274c-0003-4000-8000-000000000003"), "Freja Holm", 1309131251712000000L, new Guid("0000274c-0001-4000-8000-000000000000"), 5, 1, new Guid("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2"), "Phone died at the fork. This didn't.", null }
            });

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_Key",
            table: "AppSettings",
            column: "Key",
            unique: true,
            filter: "[TenantId] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_Key_TenantId",
            table: "AppSettings",
            columns: new[] { "Key", "TenantId" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_TenantId",
            table: "AppSettings",
            column: "TenantId");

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

        migrationBuilder.CreateIndex(
            name: "IX_Categories_TenantId_Name",
            table: "Categories",
            columns: new[] { "TenantId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "bs_document_access_document",
            schema: "sync",
            table: "DocumentAccess",
            columns: new[] { "feed_id", "id_key", "principal_key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "bs_documents_feed",
            schema: "sync",
            table: "Documents",
            columns: new[] { "feed_id", "version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "bs_feeds_scope",
            schema: "sync",
            table: "Feeds",
            columns: new[] { "collection_key", "scope_key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_HangfireCounter_ExpireAt",
            schema: "jobs",
            table: "HangfireCounter",
            column: "ExpireAt");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireCounter_Key_Value",
            schema: "jobs",
            table: "HangfireCounter",
            columns: new[] { "Key", "Value" });

        migrationBuilder.CreateIndex(
            name: "IX_HangfireHash_ExpireAt",
            schema: "jobs",
            table: "HangfireHash",
            column: "ExpireAt");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireJob_ExpireAt",
            schema: "jobs",
            table: "HangfireJob",
            column: "ExpireAt");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireJob_StateId",
            schema: "jobs",
            table: "HangfireJob",
            column: "StateId");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireJob_StateName",
            schema: "jobs",
            table: "HangfireJob",
            column: "StateName");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireList_ExpireAt",
            schema: "jobs",
            table: "HangfireList",
            column: "ExpireAt");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireQueuedJob_JobId",
            schema: "jobs",
            table: "HangfireQueuedJob",
            column: "JobId");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireQueuedJob_Queue_FetchedAt",
            schema: "jobs",
            table: "HangfireQueuedJob",
            columns: new[] { "Queue", "FetchedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_HangfireServer_Heartbeat",
            schema: "jobs",
            table: "HangfireServer",
            column: "Heartbeat");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireSet_ExpireAt",
            schema: "jobs",
            table: "HangfireSet",
            column: "ExpireAt");

        migrationBuilder.CreateIndex(
            name: "IX_HangfireSet_Key_Score",
            schema: "jobs",
            table: "HangfireSet",
            columns: new[] { "Key", "Score" });

        migrationBuilder.CreateIndex(
            name: "IX_HangfireState_JobId",
            schema: "jobs",
            table: "HangfireState",
            column: "JobId");

        migrationBuilder.CreateIndex(
            name: "IX_OAuthAuthorizationCodes_CodeHash",
            table: "OAuthAuthorizationCodes",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OAuthAuthorizationCodes_ExpiresOn",
            table: "OAuthAuthorizationCodes",
            column: "ExpiresOn");

        migrationBuilder.CreateIndex(
            name: "IX_OAuthAuthorizationCodes_TenantId",
            table: "OAuthAuthorizationCodes",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_OAuthAuthorizationCodes_UserId",
            table: "OAuthAuthorizationCodes",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_OAuthGrants_ClientId",
            table: "OAuthGrants",
            column: "ClientId");

        migrationBuilder.CreateIndex(
            name: "IX_PendingCachePurges_Tag",
            table: "PendingCachePurges",
            column: "Tag");

        migrationBuilder.CreateIndex(
            name: "IX_ProductImages_TenantId_ProductId",
            table: "ProductImages",
            columns: new[] { "TenantId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProductRatings_ProductId_RaterId",
            table: "ProductRatings",
            columns: new[] { "ProductId", "RaterId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProductRatings_TenantId_ProductId",
            table: "ProductRatings",
            columns: new[] { "TenantId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProductRatings_UserId",
            table: "ProductRatings",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ProductReviews_ProductId_Status",
            table: "ProductReviews",
            columns: new[] { "ProductId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_ProductReviews_ProductId_UserId",
            table: "ProductReviews",
            columns: new[] { "ProductId", "UserId" },
            unique: true,
            filter: "[UserId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ProductReviews_TenantId_ProductId",
            table: "ProductReviews",
            columns: new[] { "TenantId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProductReviews_UserId",
            table: "ProductReviews",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Products_ShortId",
            table: "Products",
            column: "ShortId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_CategoryPictures",
            table: "Products",
            columns: new[] { "TenantId", "CategoryId", "IsPublished", "IsFeatured", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_Products_TenantId_IsPublished_CreatedOn",
            table: "Products",
            columns: new[] { "TenantId", "IsPublished", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_Products_TenantId_IsPublished_IsFeatured_CreatedOn",
            table: "Products",
            columns: new[] { "TenantId", "IsPublished", "IsFeatured", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_Products_TenantId_Name",
            table: "Products",
            columns: new[] { "TenantId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PushNotificationSubscriptions_DeviceId",
            table: "PushNotificationSubscriptions",
            column: "DeviceId");

        migrationBuilder.CreateIndex(
            name: "IX_PushNotificationSubscriptions_ExpirationTime",
            table: "PushNotificationSubscriptions",
            column: "ExpirationTime");

        migrationBuilder.CreateIndex(
            name: "IX_PushNotificationSubscriptions_TenantId",
            table: "PushNotificationSubscriptions",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_PushNotificationSubscriptions_UserSessionId",
            table: "PushNotificationSubscriptions",
            column: "UserSessionId",
            unique: true,
            filter: "[UserSessionId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "bs_receipts_age",
            schema: "sync",
            table: "Receipts",
            columns: new[] { "feed_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "IX_RoleClaims_RoleId_ClaimType_ClaimValue",
            table: "RoleClaims",
            columns: new[] { "RoleId", "ClaimType", "ClaimValue" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Roles_Name",
            table: "Roles",
            column: "Name",
            unique: true,
            filter: "[TenantId] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Roles_Name_TenantId",
            table: "Roles",
            columns: new[] { "Name", "TenantId" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Roles_TenantId",
            table: "Roles",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "Roles",
            column: "NormalizedName");

        migrationBuilder.CreateIndex(
            name: "IX_SupportRequests_Code",
            table: "SupportRequests",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SupportRequests_TenantId",
            table: "SupportRequests",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_SupportRequests_UserId",
            table: "SupportRequests",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_SyncedFiles_Sha256",
            table: "SyncedFiles",
            column: "Sha256");

        migrationBuilder.CreateIndex(
            name: "IX_SystemPrompts_TenantId_PromptKind",
            table: "SystemPrompts",
            columns: new[] { "TenantId", "PromptKind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TenantMemberships_TenantId_UserId",
            table: "TenantMemberships",
            columns: new[] { "TenantId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TenantMemberships_TenantId_UserId_Accepted",
            table: "TenantMemberships",
            columns: new[] { "TenantId", "UserId" },
            filter: "[AcceptedOn] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_TenantMemberships_UserId",
            table: "TenantMemberships",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Tenants_Domain",
            table: "Tenants",
            column: "Domain",
            unique: true,
            filter: "[DomainVerifiedOn] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Tenants_Name",
            table: "Tenants",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TodoItemPhotos_Sha256",
            table: "TodoItemPhotos",
            column: "Sha256");

        migrationBuilder.CreateIndex(
            name: "IX_TodoItems_UserId_UpdatedAt",
            table: "TodoItems",
            columns: new[] { "UserId", "UpdatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_UserClaims_TenantId",
            table: "UserClaims",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_UserClaims_UserId_ClaimType_ClaimValue",
            table: "UserClaims",
            columns: new[] { "UserId", "ClaimType", "ClaimValue" },
            unique: true,
            filter: "[TenantId] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserClaims_UserId_ClaimType_ClaimValue_TenantId",
            table: "UserClaims",
            columns: new[] { "UserId", "ClaimType", "ClaimValue", "TenantId" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserClaims_UserId_TenantId",
            table: "UserClaims",
            columns: new[] { "UserId", "TenantId" });

        migrationBuilder.CreateIndex(
            name: "IX_UserLogins_UserId",
            table: "UserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_RoleId_UserId",
            table: "UserRoles",
            columns: new[] { "RoleId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_TenantId",
            table: "UserRoles",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "Users",
            column: "NormalizedEmail",
            unique: true,
            filter: "[NormalizedEmail] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Users_CreatedOn",
            table: "Users",
            column: "CreatedOn",
            filter: "NOT [EmailConfirmed] AND NOT [PhoneNumberConfirmed]");

        migrationBuilder.CreateIndex(
            name: "IX_Users_PhoneNumber",
            table: "Users",
            column: "PhoneNumber",
            unique: true,
            filter: "[PhoneNumber] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "Users",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_SignalRConnectionId",
            table: "UserSessions",
            column: "SignalRConnectionId",
            filter: "[SignalRConnectionId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_TenantId",
            table: "UserSessions",
            column: "TenantId");

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_UserId",
            table: "UserSessions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_WebAuthnCredential_UserId",
            table: "WebAuthnCredential",
            column: "UserId");

        migrationBuilder.AddForeignKey(
            name: "FK_HangfireJob_HangfireState_StateId",
            schema: "jobs",
            table: "HangfireJob",
            column: "StateId",
            principalSchema: "jobs",
            principalTable: "HangfireState",
            principalColumn: "Id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_HangfireJob_HangfireState_StateId",
            schema: "jobs",
            table: "HangfireJob");

        migrationBuilder.DropTable(
            name: "AppSettings");

        migrationBuilder.DropTable(
            name: "Attachments");

        migrationBuilder.DropTable(
            name: "AuditEntries");

        migrationBuilder.DropTable(
            name: "DataProtectionKeys");

        migrationBuilder.DropTable(
            name: "DocumentAccess",
            schema: "sync");

        migrationBuilder.DropTable(
            name: "Documents",
            schema: "sync");

        migrationBuilder.DropTable(
            name: "Feeds",
            schema: "sync");

        migrationBuilder.DropTable(
            name: "HangfireCounter",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireHash",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireJobParameter",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireList",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireLock",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireQueuedJob",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireServer",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireSet",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HeadSamples",
            schema: "sync");

        migrationBuilder.DropTable(
            name: "Meta",
            schema: "sync");

        migrationBuilder.DropTable(
            name: "OAuthAuthorizationCodes");

        migrationBuilder.DropTable(
            name: "OAuthGrants");

        migrationBuilder.DropTable(
            name: "PendingCachePurges");

        migrationBuilder.DropTable(
            name: "ProductImages");

        migrationBuilder.DropTable(
            name: "ProductRatings");

        migrationBuilder.DropTable(
            name: "ProductReviews");

        migrationBuilder.DropTable(
            name: "PushNotificationSubscriptions");

        migrationBuilder.DropTable(
            name: "Receipts",
            schema: "sync");

        migrationBuilder.DropTable(
            name: "RoleClaims");

        migrationBuilder.DropTable(
            name: "SupportRequests");

        migrationBuilder.DropTable(
            name: "SyncedFiles");

        migrationBuilder.DropTable(
            name: "SystemPrompts");

        migrationBuilder.DropTable(
            name: "TenantMemberships");

        migrationBuilder.DropTable(
            name: "TodoItemPhotos");

        migrationBuilder.DropTable(
            name: "UserClaims");

        migrationBuilder.DropTable(
            name: "UserLogins");

        migrationBuilder.DropTable(
            name: "UserRoles");

        migrationBuilder.DropTable(
            name: "UserTokens");

        migrationBuilder.DropTable(
            name: "WebAuthnCredential");

        migrationBuilder.DropTable(
            name: "Products");

        migrationBuilder.DropTable(
            name: "UserSessions");

        migrationBuilder.DropTable(
            name: "TodoItems");

        migrationBuilder.DropTable(
            name: "Roles");

        migrationBuilder.DropTable(
            name: "Categories");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.DropTable(
            name: "Tenants");

        migrationBuilder.DropTable(
            name: "HangfireState",
            schema: "jobs");

        migrationBuilder.DropTable(
            name: "HangfireJob",
            schema: "jobs");
    }
}
