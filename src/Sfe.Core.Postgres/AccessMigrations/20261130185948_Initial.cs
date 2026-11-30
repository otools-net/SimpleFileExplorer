using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Otools.Net.Sfe.Core.Data;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.AccessMigrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sfe");

            // SFE's collations, before the columns using them (both contexts may share a database: IF NOT EXISTS).
            migrationBuilder.Sql(PostgresCollations.CreateSql());

            migrationBuilder.CreateTable(
                name: "LogEntries",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Timestamp = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Category = table.Column<string>(type: "character varying(256)", unicode: false, maxLength: 256, nullable: false),
                    Message = table.Column<string>(type: "text", nullable: false),
                    Exception = table.Column<string>(type: "text", nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ServerProperties",
                schema: "sfe",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
                    Value = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServerProperties", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "Tenants",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Slug = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false, collation: "sfe_nocase"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Root = table.Column<string>(type: "text", nullable: true),
                    ConnectionString = table.Column<string>(type: "text", nullable: true),
                    GuestAccess = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    Disabled = table.Column<bool>(type: "boolean", nullable: false),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    RightsRevision = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "sfe_nocase"),
                    DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Source = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    Kind = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    IsServerAdmin = table.Column<bool>(type: "boolean", nullable: false),
                    Disabled = table.Column<bool>(type: "boolean", nullable: false),
                    SecurityStamp = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
                    FailedSignIns = table.Column<int>(type: "integer", nullable: false),
                    LockedUntil = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastSignIn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Groups",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "sfe_nocase"),
                    BuiltIn = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: true),
                    ExternalName = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    HomeFolder = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Groups_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantDisabledRights",
                schema: "sfe",
                columns: table => new
                {
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Right = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantDisabledRights", x => new { x.TenantId, x.Right });
                    table.ForeignKey(
                        name: "FK_TenantDisabledRights_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantSettings",
                schema: "sfe",
                columns: table => new
                {
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Key = table.Column<string>(type: "character varying(200)", unicode: false, maxLength: 200, nullable: false),
                    Value = table.Column<string>(type: "text", nullable: false),
                    Locked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSettings", x => new { x.TenantId, x.Key });
                    table.ForeignKey(
                        name: "FK_TenantSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AccessTokens",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Lookup = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    Hash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                    Prefix = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    Rights = table.Column<string>(type: "text", unicode: false, nullable: true),
                    Kind = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    ClientId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Expires = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastUsed = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastUsedFrom = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: true),
                    Revoked = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    RevokedById = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccessTokens_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AccessTokens_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Connections",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kind = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Level = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    OwnerId = table.Column<int>(type: "integer", nullable: true),
                    TenantId = table.Column<int>(type: "integer", nullable: true),
                    AllTenants = table.Column<bool>(type: "boolean", nullable: false),
                    RootPath = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Credentials = table.Column<string>(type: "text", nullable: true),
                    Account = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    AccountId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    State = table.Column<string>(type: "character varying(24)", unicode: false, maxLength: 24, nullable: false),
                    Disabled = table.Column<bool>(type: "boolean", nullable: false),
                    ReadOnly = table.Column<bool>(type: "boolean", nullable: false),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedById = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Connections", x => x.Id);
                    table.CheckConstraint("CK_Connections_Level", "(\"Level\" = 'Account' AND \"OwnerId\" IS NOT NULL AND \"TenantId\" IS NULL) OR (\"Level\" = 'Library' AND \"OwnerId\" IS NULL AND \"TenantId\" IS NOT NULL) OR (\"Level\" = 'Server' AND \"OwnerId\" IS NULL AND \"TenantId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_Connections_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Connections_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HomeFolders",
                schema: "sfe",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HomeFolders", x => new { x.UserId, x.TenantId });
                    table.ForeignKey(
                        name: "FK_HomeFolders_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HomeFolders_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuickLinks",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    IsFolder = table.Column<bool>(type: "boolean", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuickLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuickLinks_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuickLinks_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RecentFiles",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecentFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecentFiles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RecentFiles_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSettings",
                schema: "sfe",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Key = table.Column<string>(type: "character varying(200)", unicode: false, maxLength: 200, nullable: false),
                    Value = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSettings", x => new { x.UserId, x.Key });
                    table.ForeignKey(
                        name: "FK_UserSettings_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FolderRules",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    GroupId = table.Column<int>(type: "integer", nullable: true),
                    UserId = table.Column<int>(type: "integer", nullable: true),
                    Level = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedById = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FolderRules", x => x.Id);
                    table.CheckConstraint("CK_FolderRules_Principal", "(\"GroupId\" IS NULL AND \"UserId\" IS NOT NULL) OR (\"GroupId\" IS NOT NULL AND \"UserId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_FolderRules_Groups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "sfe",
                        principalTable: "Groups",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FolderRules_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FolderRules_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupMembers",
                schema: "sfe",
                columns: table => new
                {
                    GroupId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupMembers", x => new { x.GroupId, x.UserId });
                    table.ForeignKey(
                        name: "FK_GroupMembers_Groups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "sfe",
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GroupMembers_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupRights",
                schema: "sfe",
                columns: table => new
                {
                    GroupId = table.Column<int>(type: "integer", nullable: false),
                    Right = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupRights", x => new { x.GroupId, x.Right });
                    table.ForeignKey(
                        name: "FK_GroupRights_Groups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "sfe",
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ConnectionFolderRules",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ConnectionId = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    GroupId = table.Column<int>(type: "integer", nullable: true),
                    UserId = table.Column<int>(type: "integer", nullable: true),
                    Level = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    ItemId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedById = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionFolderRules", x => x.Id);
                    table.CheckConstraint("CK_ConnectionFolderRules_Principal", "(\"GroupId\" IS NULL AND \"UserId\" IS NOT NULL) OR (\"GroupId\" IS NOT NULL AND \"UserId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_ConnectionFolderRules_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalSchema: "sfe",
                        principalTable: "Connections",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ConnectionFolderRules_Groups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "sfe",
                        principalTable: "Groups",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ConnectionFolderRules_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConnectionFolderRules_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ConnectionGroups",
                schema: "sfe",
                columns: table => new
                {
                    ConnectionId = table.Column<int>(type: "integer", nullable: false),
                    GroupId = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionGroups", x => new { x.ConnectionId, x.GroupId });
                    table.ForeignKey(
                        name: "FK_ConnectionGroups_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalSchema: "sfe",
                        principalTable: "Connections",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ConnectionGroups_Groups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "sfe",
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ConnectionTenants",
                schema: "sfe",
                columns: table => new
                {
                    ConnectionId = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionTenants", x => new { x.ConnectionId, x.TenantId });
                    table.ForeignKey(
                        name: "FK_ConnectionTenants_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalSchema: "sfe",
                        principalTable: "Connections",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ConnectionTenants_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccessTokens_Lookup",
                schema: "sfe",
                table: "AccessTokens",
                column: "Lookup",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccessTokens_TenantId",
                schema: "sfe",
                table: "AccessTokens",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AccessTokens_UserId",
                schema: "sfe",
                table: "AccessTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionFolderRules_ConnectionId",
                schema: "sfe",
                table: "ConnectionFolderRules",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionFolderRules_GroupId",
                schema: "sfe",
                table: "ConnectionFolderRules",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionFolderRules_TenantId_ConnectionId",
                schema: "sfe",
                table: "ConnectionFolderRules",
                columns: new[] { "TenantId", "ConnectionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionFolderRules_UserId",
                schema: "sfe",
                table: "ConnectionFolderRules",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionGroups_GroupId",
                schema: "sfe",
                table: "ConnectionGroups",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Connections_OwnerId",
                schema: "sfe",
                table: "Connections",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Connections_TenantId",
                schema: "sfe",
                table: "Connections",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionTenants_TenantId",
                schema: "sfe",
                table: "ConnectionTenants",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FolderRules_GroupId",
                schema: "sfe",
                table: "FolderRules",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_FolderRules_TenantId",
                schema: "sfe",
                table: "FolderRules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FolderRules_UserId",
                schema: "sfe",
                table: "FolderRules",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMembers_UserId",
                schema: "sfe",
                table: "GroupMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_TenantId_Name",
                schema: "sfe",
                table: "Groups",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HomeFolders_TenantId",
                schema: "sfe",
                table: "HomeFolders",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_LogEntries_TenantId_Id",
                schema: "sfe",
                table: "LogEntries",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_LogEntries_Timestamp",
                schema: "sfe",
                table: "LogEntries",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_QuickLinks_TenantId",
                schema: "sfe",
                table: "QuickLinks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_QuickLinks_UserId_TenantId",
                schema: "sfe",
                table: "QuickLinks",
                columns: new[] { "UserId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecentFiles_TenantId",
                schema: "sfe",
                table: "RecentFiles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RecentFiles_UserId_TenantId_OpenedAt",
                schema: "sfe",
                table: "RecentFiles",
                columns: new[] { "UserId", "TenantId", "OpenedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Slug",
                schema: "sfe",
                table: "Tenants",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Source_ExternalId",
                schema: "sfe",
                table: "Users",
                columns: new[] { "Source", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_UserName",
                schema: "sfe",
                table: "Users",
                column: "UserName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccessTokens",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "ConnectionFolderRules",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "ConnectionGroups",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "ConnectionTenants",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "FolderRules",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "GroupMembers",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "GroupRights",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "HomeFolders",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "LogEntries",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "QuickLinks",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "RecentFiles",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "ServerProperties",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TenantDisabledRights",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TenantSettings",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "UserSettings",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "Connections",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "Groups",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "Tenants",
                schema: "sfe");
        }
    }
}
