using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.AccessMigrations
{
    /// <inheritdoc />
    public partial class PublicShareDrops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "DropFileLimit",
                schema: "sfe",
                table: "PublicShares",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DropLimit",
                schema: "sfe",
                table: "PublicShares",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DroppedBytes",
                schema: "sfe",
                table: "PublicShares",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DroppedFiles",
                schema: "sfe",
                table: "PublicShares",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DropsTold",
                schema: "sfe",
                table: "PublicShares",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastDropped",
                schema: "sfe",
                table: "PublicShares",
                type: "timestamp without time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DropFileLimit",
                schema: "sfe",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DropLimit",
                schema: "sfe",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DroppedBytes",
                schema: "sfe",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DroppedFiles",
                schema: "sfe",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "DropsTold",
                schema: "sfe",
                table: "PublicShares");

            migrationBuilder.DropColumn(
                name: "LastDropped",
                schema: "sfe",
                table: "PublicShares");
        }
    }
}
