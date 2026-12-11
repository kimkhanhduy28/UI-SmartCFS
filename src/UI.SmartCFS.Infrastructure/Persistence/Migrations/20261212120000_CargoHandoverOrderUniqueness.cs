using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UI.SmartCFS.Infrastructure.Persistence;

#nullable disable

namespace UI.SmartCFS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261212120000_CargoHandoverOrderUniqueness")]
public partial class CargoHandoverOrderUniqueness : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The initial migration already created a non-unique index with this name.
        // Replace it rather than attempting to create a duplicate index.
        migrationBuilder.DropIndex(
            name: "IX_CargoHandovers_OutboundOrderId",
            table: "CargoHandovers");

        migrationBuilder.CreateIndex(
            name: "IX_CargoHandovers_OutboundOrderId",
            table: "CargoHandovers",
            column: "OutboundOrderId",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CargoHandovers_OutboundOrderId",
            table: "CargoHandovers");

        migrationBuilder.CreateIndex(
            name: "IX_CargoHandovers_OutboundOrderId",
            table: "CargoHandovers",
            column: "OutboundOrderId");
    }
}
