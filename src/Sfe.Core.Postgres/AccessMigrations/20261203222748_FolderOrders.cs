using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.AccessMigrations
{
    /// <inheritdoc />
    public partial class FolderOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FolderOrders",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Sort = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Descending = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FolderOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FolderOrders_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FolderOrders_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FolderOrders_TenantId",
                schema: "sfe",
                table: "FolderOrders",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FolderOrders_UserId_TenantId",
                schema: "sfe",
                table: "FolderOrders",
                columns: new[] { "UserId", "TenantId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FolderOrders",
                schema: "sfe");
        }
    }
}
