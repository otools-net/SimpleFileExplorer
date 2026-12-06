using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.AccessMigrations
{
    /// <inheritdoc />
    public partial class PublicShares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PublicShares",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Lookup = table.Column<string>(type: "character varying(11)", unicode: false, maxLength: 11, nullable: false),
                    SecretHash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                    SecretProtected = table.Column<string>(type: "text", nullable: true),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    PassStamp = table.Column<int>(type: "integer", nullable: false),
                    AllowDownload = table.Column<bool>(type: "boolean", nullable: false),
                    ShowSubfolders = table.Column<bool>(type: "boolean", nullable: false),
                    DownloadLimit = table.Column<int>(type: "integer", nullable: true),
                    DownloadCount = table.Column<int>(type: "integer", nullable: false),
                    OpenCount = table.Column<int>(type: "integer", nullable: false),
                    LastOpened = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Expires = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Ended = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    EndReason = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicShares", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PublicShares_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PublicShares_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PublicShareItems",
                schema: "sfe",
                columns: table => new
                {
                    ShareId = table.Column<long>(type: "bigint", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicShareItems", x => new { x.ShareId, x.Position });
                    table.ForeignKey(
                        name: "FK_PublicShareItems_PublicShares_ShareId",
                        column: x => x.ShareId,
                        principalSchema: "sfe",
                        principalTable: "PublicShares",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_Expires",
                schema: "sfe",
                table: "PublicShares",
                column: "Expires");

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_Lookup",
                schema: "sfe",
                table: "PublicShares",
                column: "Lookup",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_TenantId_Id",
                schema: "sfe",
                table: "PublicShares",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_UserId_Id",
                schema: "sfe",
                table: "PublicShares",
                columns: new[] { "UserId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PublicShareItems",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "PublicShares",
                schema: "sfe");
        }
    }
}
