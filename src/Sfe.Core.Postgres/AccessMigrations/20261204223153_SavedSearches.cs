using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.AccessMigrations
{
    /// <inheritdoc />
    public partial class SavedSearches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Descending",
                schema: "sfe",
                table: "QuickLinks",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "sfe",
                table: "QuickLinks",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Query",
                schema: "sfe",
                table: "QuickLinks",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sort",
                schema: "sfe",
                table: "QuickLinks",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Descending",
                schema: "sfe",
                table: "QuickLinks");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "sfe",
                table: "QuickLinks");

            migrationBuilder.DropColumn(
                name: "Query",
                schema: "sfe",
                table: "QuickLinks");

            migrationBuilder.DropColumn(
                name: "Sort",
                schema: "sfe",
                table: "QuickLinks");
        }
    }
}
