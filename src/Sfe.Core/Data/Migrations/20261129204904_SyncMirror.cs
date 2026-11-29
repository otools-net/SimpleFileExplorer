using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class SyncMirror : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeleteLimitCount",
                schema: "SFE",
                table: "SyncJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeleteLimitPercent",
                schema: "SFE",
                table: "SyncJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Exclusions",
                schema: "SFE",
                table: "SyncJobs",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "LastSourceFiles",
                schema: "SFE",
                table: "SyncJobs",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeleteLimitCount",
                schema: "SFE",
                table: "SyncJobs");

            migrationBuilder.DropColumn(
                name: "DeleteLimitPercent",
                schema: "SFE",
                table: "SyncJobs");

            migrationBuilder.DropColumn(
                name: "Exclusions",
                schema: "SFE",
                table: "SyncJobs");

            migrationBuilder.DropColumn(
                name: "LastSourceFiles",
                schema: "SFE",
                table: "SyncJobs");
        }
    }
}
