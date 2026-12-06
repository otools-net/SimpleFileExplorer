using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class MusicTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Album",
                schema: "sfe",
                table: "Files",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                collation: "sfe_nocase");

            migrationBuilder.AddColumn<string>(
                name: "AlbumArtist",
                schema: "sfe",
                table: "Files",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                collation: "sfe_nocase");

            migrationBuilder.AddColumn<string>(
                name: "Artist",
                schema: "sfe",
                table: "Files",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                collation: "sfe_nocase");

            migrationBuilder.AddColumn<int>(
                name: "DiscNumber",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Genre",
                schema: "sfe",
                table: "Files",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                collation: "sfe_nocase");

            migrationBuilder.AddColumn<int>(
                name: "MusicTagsVersion",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReleaseYear",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrackNumber",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TrackTitle",
                schema: "sfe",
                table: "Files",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_Artist",
                schema: "sfe",
                table: "Files",
                column: "Artist");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Extension_MusicTagsVersion_Id",
                schema: "sfe",
                table: "Files",
                columns: new[] { "Extension", "MusicTagsVersion", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_Artist",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_Extension_MusicTagsVersion_Id",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Album",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "AlbumArtist",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Artist",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DiscNumber",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Genre",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "MusicTagsVersion",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "ReleaseYear",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TrackNumber",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TrackTitle",
                schema: "sfe",
                table: "Files");
        }
    }
}
