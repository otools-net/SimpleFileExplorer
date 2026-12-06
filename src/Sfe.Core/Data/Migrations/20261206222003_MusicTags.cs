using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class MusicTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Album",
                schema: "SFE",
                table: "Files",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AlbumArtist",
                schema: "SFE",
                table: "Files",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Artist",
                schema: "SFE",
                table: "Files",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiscNumber",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Genre",
                schema: "SFE",
                table: "Files",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MusicTagsVersion",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReleaseYear",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrackNumber",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TrackTitle",
                schema: "SFE",
                table: "Files",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_Artist",
                schema: "SFE",
                table: "Files",
                column: "Artist");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Extension_MusicTagsVersion_Id",
                schema: "SFE",
                table: "Files",
                columns: new[] { "Extension", "MusicTagsVersion", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_Artist",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_Extension_MusicTagsVersion_Id",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Album",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "AlbumArtist",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Artist",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DiscNumber",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Genre",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "MusicTagsVersion",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "ReleaseYear",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TrackNumber",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TrackTitle",
                schema: "SFE",
                table: "Files");
        }
    }
}
