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
        // Keep the original FK-supporting index and add a separately named unique index.
        migrationBuilder.CreateIndex(
            name: "UX_CargoHandovers_OutboundOrderId",
            table: "CargoHandovers",
            column: "OutboundOrderId",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "UX_CargoHandovers_OutboundOrderId",
            table: "CargoHandovers");
    }
}
