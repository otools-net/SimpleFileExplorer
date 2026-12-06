using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class PictureHashes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PictureHash",
                schema: "SFE",
                table: "Files",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PictureHashVersion",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_Extension_PictureHashVersion_Id",
                schema: "SFE",
                table: "Files",
                columns: new[] { "Extension", "PictureHashVersion", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Files_PictureHash_Id",
                schema: "SFE",
                table: "Files",
                columns: new[] { "PictureHash", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_Extension_PictureHashVersion_Id",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_PictureHash_Id",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "PictureHash",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "PictureHashVersion",
                schema: "SFE",
                table: "Files");
        }
    }
}
