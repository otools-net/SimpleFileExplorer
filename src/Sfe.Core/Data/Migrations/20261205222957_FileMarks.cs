using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class FileMarks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Ratings",
                schema: "SFE",
                table: "TrashEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                schema: "SFE",
                table: "MissingFiles",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FileMarks",
                schema: "SFE",
                columns: table => new
                {
                    FileId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileMarks", x => new { x.FileId, x.UserId });
                    table.ForeignKey(
                        name: "FK_FileMarks_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "SFE",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MissingFileFavourites",
                schema: "SFE",
                columns: table => new
                {
                    MissingFileId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissingFileFavourites", x => new { x.MissingFileId, x.UserId });
                    table.ForeignKey(
                        name: "FK_MissingFileFavourites_MissingFiles_MissingFileId",
                        column: x => x.MissingFileId,
                        principalSchema: "SFE",
                        principalTable: "MissingFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrashFavourites",
                schema: "SFE",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TrashEntryId = table.Column<int>(type: "int", nullable: false),
                    Path = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrashFavourites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrashFavourites_TrashEntries_TrashEntryId",
                        column: x => x.TrashEntryId,
                        principalSchema: "SFE",
                        principalTable: "TrashEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Files_Rating",
                schema: "SFE",
                table: "Files",
                column: "Rating");

            migrationBuilder.CreateIndex(
                name: "IX_FileMarks_UserId",
                schema: "SFE",
                table: "FileMarks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_MissingFileFavourites_UserId",
                schema: "SFE",
                table: "MissingFileFavourites",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TrashFavourites_TrashEntryId",
                schema: "SFE",
                table: "TrashFavourites",
                column: "TrashEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_TrashFavourites_UserId",
                schema: "SFE",
                table: "TrashFavourites",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileMarks",
                schema: "SFE");

            migrationBuilder.DropTable(
                name: "MissingFileFavourites",
                schema: "SFE");

            migrationBuilder.DropTable(
                name: "TrashFavourites",
                schema: "SFE");

            migrationBuilder.DropIndex(
                name: "IX_Files_Rating",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Ratings",
                schema: "SFE",
                table: "TrashEntries");

            migrationBuilder.DropColumn(
                name: "Rating",
                schema: "SFE",
                table: "MissingFiles");

            migrationBuilder.DropColumn(
                name: "Rating",
                schema: "SFE",
                table: "Files");
        }
    }
}
