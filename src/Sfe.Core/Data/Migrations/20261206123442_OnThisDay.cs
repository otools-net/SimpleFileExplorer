using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class OnThisDay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TakenMonthDay",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true,
                computedColumnSql: "MONTH([TakenAt]) * 100 + DAY([TakenAt])",
                stored: false);

            migrationBuilder.CreateIndex(
                name: "IX_Files_TakenMonthDay_TakenAt",
                schema: "SFE",
                table: "Files",
                columns: new[] { "TakenMonthDay", "TakenAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_TakenMonthDay_TakenAt",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TakenMonthDay",
                schema: "SFE",
                table: "Files");
        }
    }
}
