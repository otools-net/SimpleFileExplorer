using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class PictureHashes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PictureHash",
                schema: "sfe",
                table: "Files",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PictureHashVersion",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_Extension_PictureHashVersion_Id",
                schema: "sfe",
                table: "Files",
                columns: new[] { "Extension", "PictureHashVersion", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Files_PictureHash_Id",
                schema: "sfe",
                table: "Files",
                columns: new[] { "PictureHash", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_Extension_PictureHashVersion_Id",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_PictureHash_Id",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "PictureHash",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "PictureHashVersion",
                schema: "sfe",
                table: "Files");
        }
    }
}
