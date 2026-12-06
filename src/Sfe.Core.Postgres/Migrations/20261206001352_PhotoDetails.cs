using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class PhotoDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CameraMake",
                schema: "sfe",
                table: "Files",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                collation: "sfe_nocase");

            migrationBuilder.AddColumn<string>(
                name: "CameraModel",
                schema: "sfe",
                table: "Files",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                collation: "sfe_nocase");

            migrationBuilder.AddColumn<int>(
                name: "DetailsVersion",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Iso",
                schema: "sfe",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                schema: "sfe",
                table: "Files",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                schema: "sfe",
                table: "Files",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TakenAt",
                schema: "sfe",
                table: "Files",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "TakenAtOffset",
                schema: "sfe",
                table: "Files",
                type: "smallint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_Extension_DetailsVersion_Id",
                schema: "sfe",
                table: "Files",
                columns: new[] { "Extension", "DetailsVersion", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Files_TakenAt",
                schema: "sfe",
                table: "Files",
                column: "TakenAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_Extension_DetailsVersion_Id",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_TakenAt",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "CameraMake",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "CameraModel",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DetailsVersion",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Iso",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Latitude",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Longitude",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TakenAt",
                schema: "sfe",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TakenAtOffset",
                schema: "sfe",
                table: "Files");
        }
    }
}
