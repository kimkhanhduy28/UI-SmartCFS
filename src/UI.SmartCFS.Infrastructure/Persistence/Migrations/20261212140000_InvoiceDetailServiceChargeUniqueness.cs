using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UI.SmartCFS.Infrastructure.Persistence;

#nullable disable

namespace UI.SmartCFS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261212140000_InvoiceDetailServiceChargeUniqueness")]
public partial class InvoiceDetailServiceChargeUniqueness : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "UX_InvoiceDetails_ServiceChargeId",
            table: "InvoiceDetails",
            column: "ServiceChargeId",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_InvoiceDetails_ServiceChargeId",
            table: "InvoiceDetails");
    }
}
