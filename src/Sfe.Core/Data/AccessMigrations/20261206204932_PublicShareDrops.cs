using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.AccessMigrations
{
    /// <inheritdoc />
    public partial class PublicShareDrops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "DropFileLimit",
                schema: "SFE",
                table: "PublicShares",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DropLimit",
                schema: "SFE",
                table: "PublicShares",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DroppedBytes",
                schema: "SFE",
                table: "PublicShares",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DroppedFiles",
                schema: "SFE",
                table: "PublicShares",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DropsTold",
                schema: "SFE",
                table: "PublicShares",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastDropped",
                schema: "SFE",
                table: "PublicShares",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DropFileLimit",
                schema: "SFE",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DropLimit",
                schema: "SFE",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DroppedBytes",
                schema: "SFE",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DroppedFiles",
                schema: "SFE",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DropsTold",
                schema: "SFE",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "LastDropped",
                schema: "SFE",
                table: "PublicShares");
        }
    }
}
