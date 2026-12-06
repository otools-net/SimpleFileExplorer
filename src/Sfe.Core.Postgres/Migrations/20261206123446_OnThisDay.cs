using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class OnThisDay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TakenMonthDay",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true,
                computedColumnSql: "CAST(date_part('month', \"TakenAt\") * 100 + date_part('day', \"TakenAt\") AS integer)",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_TakenMonthDay_TakenAt",
                schema: "sfe",
                table: "Files",
                columns: new[] { "TakenMonthDay", "TakenAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_TakenMonthDay_TakenAt",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TakenMonthDay",
                schema: "sfe",
                table: "Files");
        }
    }
}
