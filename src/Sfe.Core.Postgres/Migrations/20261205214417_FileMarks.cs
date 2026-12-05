using System;
using Microsoft.EntityFrameworkCore.Migrations;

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileMarks",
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
