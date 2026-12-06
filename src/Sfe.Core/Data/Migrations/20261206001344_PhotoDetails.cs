using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhotoDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CameraMake",
                schema: "SFE",
                table: "Files",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CameraModel",
                schema: "SFE",
                table: "Files",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DetailsVersion",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Iso",
                schema: "SFE",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                schema: "SFE",
                table: "Files",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                schema: "SFE",
                table: "Files",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TakenAt",
                schema: "SFE",
                table: "Files",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "TakenAtOffset",
                schema: "SFE",
                table: "Files",
                type: "smallint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_Extension_DetailsVersion_Id",
                schema: "SFE",
                table: "Files",
                columns: new[] { "Extension", "DetailsVersion", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Files_TakenAt",
                schema: "SFE",
                table: "Files",
                column: "TakenAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Files_Extension_DetailsVersion_Id",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_TakenAt",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "CameraMake",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "CameraModel",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DetailsVersion",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Iso",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Latitude",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Longitude",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TakenAt",
                schema: "SFE",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "TakenAtOffset",
                schema: "SFE",
                table: "Files");
        }
    }
}
