using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.AccessMigrations
{
    /// <inheritdoc />
    public partial class PublicShares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PublicShares",
                schema: "SFE",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    Path = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Lookup = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    SecretHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    SecretProtected = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PassStamp = table.Column<int>(type: "int", nullable: false),
                    AllowDownload = table.Column<bool>(type: "bit", nullable: false),
                    ShowSubfolders = table.Column<bool>(type: "bit", nullable: false),
                    DownloadLimit = table.Column<int>(type: "int", nullable: true),
                    DownloadCount = table.Column<int>(type: "int", nullable: false),
                    OpenCount = table.Column<int>(type: "int", nullable: false),
                    LastOpened = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Expires = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Ended = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndReason = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicShares", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PublicShares_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "SFE",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PublicShares_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "SFE",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PublicShareItems",
                schema: "SFE",
                columns: table => new
                {
                    ShareId = table.Column<long>(type: "bigint", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Path = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicShareItems", x => new { x.ShareId, x.Position });
                    table.ForeignKey(
                        name: "FK_PublicShareItems_PublicShares_ShareId",
                        column: x => x.ShareId,
                        principalSchema: "SFE",
                        principalTable: "PublicShares",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_Expires",
                schema: "SFE",
                table: "PublicShares",
                column: "Expires");

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_Lookup",
                schema: "SFE",
                table: "PublicShares",
                column: "Lookup",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_TenantId_Id",
                schema: "SFE",
                table: "PublicShares",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_UserId_Id",
                schema: "SFE",
                table: "PublicShares",
                columns: new[] { "UserId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PublicShareItems",
                schema: "SFE");

            migrationBuilder.DropTable(
                name: "PublicShares",
                schema: "SFE");
        }
    }
}
