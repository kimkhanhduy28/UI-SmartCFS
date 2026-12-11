using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UI.SmartCFS.Infrastructure.Persistence;

#nullable disable

namespace UI.SmartCFS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261212130000_PaymentTransactionReferenceUniqueness")]
public partial class PaymentTransactionReferenceUniqueness : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Payments_TransactionReference",
            table: "Payments",
            column: "TransactionReference",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Payments_TransactionReference",
            table: "Payments");
    }
}
