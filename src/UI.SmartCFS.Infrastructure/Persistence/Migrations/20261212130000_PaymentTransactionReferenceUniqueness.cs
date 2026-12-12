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
        migrationBuilder.AlterColumn<string>(
            name: "TransactionReference",
            table: "Payments",
            type: "varchar(100)",
            maxLength: 100,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "longtext");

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

        migrationBuilder.AlterColumn<string>(
            name: "TransactionReference",
            table: "Payments",
            type: "longtext",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(100)",
            oldMaxLength: 100);
    }
}
