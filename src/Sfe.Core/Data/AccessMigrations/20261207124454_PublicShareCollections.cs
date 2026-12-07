using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.AccessMigrations
{
    /// <inheritdoc />
    public partial class PublicShareCollections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CollectionId",
                schema: "SFE",
                table: "PublicShares",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicShares_TenantId_CollectionId",
                schema: "SFE",
                table: "PublicShares",
                columns: new[] { "TenantId", "CollectionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PublicShares_TenantId_CollectionId",
                schema: "SFE",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "CollectionId",
                schema: "SFE",
                table: "PublicShares");
        }
    }
}
