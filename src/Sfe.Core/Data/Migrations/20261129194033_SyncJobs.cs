using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class SyncJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SyncJobs",
                schema: "SFE",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SourceConnectionId = table.Column<int>(type: "int", nullable: true),
                    SourcePath = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    TargetConnectionId = table.Column<int>(type: "int", nullable: true),
                    TargetPath = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Mode = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    ForGoodAllowed = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<int>(type: "int", nullable: false),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastRun = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncJobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SyncRecords",
                schema: "SFE",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    Folder = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    SourceSize = table.Column<long>(type: "bigint", nullable: false),
                    SourceModified = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SourceHash = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: true),
                    TargetSize = table.Column<long>(type: "bigint", nullable: false),
                    TargetModified = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TargetHash = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SyncRecords_SyncJobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "SFE",
                        principalTable: "SyncJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SyncRecords_JobId_Folder",
                schema: "SFE",
                table: "SyncRecords",
                columns: new[] { "JobId", "Folder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SyncRecords",
                schema: "SFE");

            migrationBuilder.DropTable(
                name: "SyncJobs",
                schema: "SFE");
        }
    }
}
