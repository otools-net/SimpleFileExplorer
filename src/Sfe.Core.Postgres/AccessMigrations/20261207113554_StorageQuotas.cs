using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Postgres.AccessMigrations
{
    /// <inheritdoc />
    public partial class StorageQuotas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "DefaultQuotaMegabytes",
                schema: "sfe",
                table: "Tenants",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StorageQuotas",
                schema: "sfe",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<int>(type: "integer", nullable: false),
                    LimitMegabytes = table.Column<long>(type: "bigint", nullable: true),
                    UsedBytes = table.Column<long>(type: "bigint", nullable: true),
                    CountedPath = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    CountedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageQuotas", x => new { x.UserId, x.TenantId });
                    table.ForeignKey(
                        name: "FK_StorageQuotas_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "sfe",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StorageQuotas_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfe",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorageQuotas_TenantId",
                schema: "sfe",
                table: "StorageQuotas",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StorageQuotas",
                schema: "sfe");

            migrationBuilder.DropColumn(
                name: "DefaultQuotaMegabytes",
                schema: "sfe",
                table: "Tenants");
        }
    }
}
