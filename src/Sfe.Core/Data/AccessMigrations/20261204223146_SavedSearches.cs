using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.AccessMigrations
{
    /// <inheritdoc />
    public partial class SavedSearches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Descending",
                schema: "SFE",
                table: "QuickLinks",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "SFE",
                table: "QuickLinks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Query",
                schema: "SFE",
                table: "QuickLinks",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sort",
                schema: "SFE",
                table: "QuickLinks",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Descending",
                schema: "SFE",
                table: "QuickLinks");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "SFE",
                table: "QuickLinks");

            migrationBuilder.DropColumn(
                name: "Query",
                schema: "SFE",
                table: "QuickLinks");

            migrationBuilder.DropColumn(
                name: "Sort",
                schema: "SFE",
                table: "QuickLinks");
        }
    }
}
