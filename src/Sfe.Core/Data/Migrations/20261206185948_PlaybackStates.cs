using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlaybackStates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlaybackStates",
                schema: "SFE",
                columns: table => new
                {
                    FileId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Position = table.Column<double>(type: "float", nullable: false),
                    Duration = table.Column<double>(type: "float", nullable: true),
                    Finished = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlaybackStates", x => new { x.FileId, x.UserId });
                    table.ForeignKey(
                        name: "FK_PlaybackStates_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "SFE",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlaybackStates_UserId_UpdatedAt",
                schema: "SFE",
                table: "PlaybackStates",
                columns: new[] { "UserId", "UpdatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlaybackStates",
                schema: "SFE");
        }
    }
}
