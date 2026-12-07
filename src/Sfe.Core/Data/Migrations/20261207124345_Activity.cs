using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Activity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ActivityEntries",
                schema: "SFE",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Folder = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    FromFolder = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    Actor = table.Column<int>(type: "int", nullable: false),
                    ActorId = table.Column<int>(type: "int", nullable: true),
                    Count = table.Column<int>(type: "int", nullable: false),
                    Folders = table.Column<bool>(type: "bit", nullable: false),
                    Names = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivityEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEntries_At_Id",
                schema: "SFE",
                table: "ActivityEntries",
                columns: new[] { "At", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEntries_Folder_At",
                schema: "SFE",
                table: "ActivityEntries",
                columns: new[] { "Folder", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEntries_Kind_At",
                schema: "SFE",
                table: "ActivityEntries",
                columns: new[] { "Kind", "At" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ActivityEntries",
                schema: "SFE");
        }
    }
}
