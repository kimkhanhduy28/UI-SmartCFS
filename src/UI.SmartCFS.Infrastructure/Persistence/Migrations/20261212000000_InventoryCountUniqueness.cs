using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UI.SmartCFS.Infrastructure.Persistence;

#nullable disable

namespace UI.SmartCFS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261212000000_InventoryCountUniqueness")]
public partial class InventoryCountUniqueness : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "CountCode",
            table: "InventoryCounts",
            type: "varchar(50)",
            maxLength: 50,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "longtext");

        migrationBuilder.CreateIndex(
            name: "IX_InventoryCounts_CountCode",
            table: "InventoryCounts",
            column: "CountCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InventoryCountDetails_InventoryCountId_CargoId_LocationId",
            table: "InventoryCountDetails",
            columns: new[] { "InventoryCountId", "CargoId", "LocationId" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_InventoryCounts_CountCode",
            table: "InventoryCounts");

        migrationBuilder.DropIndex(
            name: "IX_InventoryCountDetails_InventoryCountId_CargoId_LocationId",
            table: "InventoryCountDetails");

        migrationBuilder.AlterColumn<string>(
            name: "CountCode",
            table: "InventoryCounts",
            type: "longtext",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(50)",
            oldMaxLength: 50);
    }
}