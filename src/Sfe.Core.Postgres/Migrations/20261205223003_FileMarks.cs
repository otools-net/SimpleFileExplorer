using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class FileMarks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Ratings",
                schema: "sfe",
                table: "TrashEntries",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                schema: "sfe",
                table: "MissingFiles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FileMarks",
                schema: "sfe",
                columns: table => new
                {
                    FileId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileMarks", x => new { x.FileId, x.UserId });
                    table.ForeignKey(
                        name: "FK_FileMarks_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "sfe",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MissingFileFavourites",
                schema: "sfe",
                columns: table => new
                {
                    MissingFileId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissingFileFavourites", x => new { x.MissingFileId, x.UserId });
                    table.ForeignKey(
                        name: "FK_MissingFileFavourites_MissingFiles_MissingFileId",
                        column: x => x.MissingFileId,
                        principalSchema: "sfe",
                        principalTable: "MissingFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrashFavourites",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TrashEntryId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "text", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrashFavourites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrashFavourites_TrashEntries_TrashEntryId",
                        column: x => x.TrashEntryId,
                        principalSchema: "sfe",
                        principalTable: "TrashEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Files_Rating",
                schema: "sfe",
                table: "Files",
                column: "Rating");

            migrationBuilder.CreateIndex(
                name: "IX_FileMarks_UserId",
                schema: "sfe",
                table: "FileMarks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_MissingFileFavourites_UserId",
                schema: "sfe",
                table: "MissingFileFavourites",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TrashFavourites_TrashEntryId",
                schema: "sfe",
                table: "TrashFavourites",
                column: "TrashEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_TrashFavourites_UserId",
                schema: "sfe",
                table: "TrashFavourites",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileMarks",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "MissingFileFavourites",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TrashFavourites",
                schema: "sfe");

            migrationBuilder.DropIndex(
                name: "IX_Files_Rating",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Ratings",
                schema: "sfe",
                table: "TrashEntries");

            migrationBuilder.DropColumn(
                name: "Rating",
                schema: "sfe",
                table: "MissingFiles");

            migrationBuilder.DropColumn(
                name: "Rating",
                schema: "sfe",
                table: "Files");
        }
    }
}
