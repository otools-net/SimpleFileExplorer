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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileMarks",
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
