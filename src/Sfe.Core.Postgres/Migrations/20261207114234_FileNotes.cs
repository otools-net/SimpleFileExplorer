using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class FileNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FileNotes",
                schema: "sfe",
                columns: table => new
                {
                    FileId = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    AuthorId = table.Column<int>(type: "integer", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileNotes", x => x.FileId);
                    table.ForeignKey(
                        name: "FK_FileNotes_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "sfe",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MissingFileNotes",
                schema: "sfe",
                columns: table => new
                {
                    MissingFileId = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    AuthorId = table.Column<int>(type: "integer", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissingFileNotes", x => x.MissingFileId);
                    table.ForeignKey(
                        name: "FK_MissingFileNotes_MissingFiles_MissingFileId",
                        column: x => x.MissingFileId,
                        principalSchema: "sfe",
                        principalTable: "MissingFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrashNotes",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TrashEntryId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "text", nullable: false),
                    Text = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    AuthorId = table.Column<int>(type: "integer", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrashNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrashNotes_TrashEntries_TrashEntryId",
                        column: x => x.TrashEntryId,
                        principalSchema: "sfe",
                        principalTable: "TrashEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrashNotes_TrashEntryId",
                schema: "sfe",
                table: "TrashNotes",
                column: "TrashEntryId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileNotes",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "MissingFileNotes",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TrashNotes",
                schema: "sfe");
        }
    }
}
