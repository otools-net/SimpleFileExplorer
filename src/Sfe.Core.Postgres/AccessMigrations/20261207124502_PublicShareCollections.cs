using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.AccessMigrations
{
    /// <inheritdoc />
    public partial class PublicShareCollections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CollectionId",
                schema: "sfe",
                table: "PublicShares",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_TenantId_CollectionId",
                schema: "sfe",
                table: "PublicShares",
                columns: new[] { "TenantId", "CollectionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PublicShares_TenantId_CollectionId",
                schema: "sfe",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "CollectionId",
                schema: "sfe",
                table: "PublicShares");
        }
    }
}
