using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.Billing;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Infrastructure.Features.Billing;
using UI.SmartCFS.Infrastructure.Persistence;
using UI.SmartCFS.Application.Features.Billing.DTOs;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class BillingWorkflowTests
{
    [Fact]
    public async Task ChargeUsesCurrentGeneralRateAndRoundsSubtotalAndTaxToCurrencyPrecision()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUST-RATE-001", CompanyName = "Rate Test Customer" };
        var serviceType = new ServiceType
        {
            ServiceCode = "ST-RATE-001",
            ServiceName = "Storage",
            Unit = "DAY",
            DefaultUnitPrice = 5m
        };
        db.AddRange(customer, serviceType);
        await db.SaveChangesAsync();

        var billing = new BillingService(db);
        var today = DateTime.UtcNow;
        await billing.CreateRateAsync(new CreateServiceRateRequest(
            serviceType.Id, "RATE-CURRENT-001", null, 10.01m, "USD",
            today.AddDays(-1), today.AddDays(1)), CancellationToken.None);

        var charge = await billing.CreateChargeAsync(new CreateServiceChargeRequest(
            "CHG-RATE-001", serviceType.Id, customer.Id, null, null,
            1.5m, null, 10m, "VND", "Storage charge", null), CancellationToken.None);

        Assert.Equal(10.01m, charge.UnitPrice);
        Assert.Equal("USD", charge.Currency);
        Assert.Equal(15.02m, charge.Subtotal);
        Assert.Equal(1.50m, charge.TaxAmount);
        Assert.Equal(16.52m, charge.TotalAmount);
    }

    [Fact]
    public async Task PartialPaymentsUpdateOutstandingAndCompleteInvoiceOnlyAtFullAmount()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, invoice) = CreateInvoice();
        db.AddRange(customer, invoice);
        await db.SaveChangesAsync();

        var billing = new BillingService(db);
        var first = await billing.RecordPaymentAsync(invoice.Id,
            Payment("PAY-001", 40m, "TX-001"), null, CancellationToken.None);

        Assert.Equal("Completed", first.Status);
        var partiallyPaid = await db.Invoices.SingleAsync(x => x.Id == invoice.Id);
        Assert.Equal(40m, partiallyPaid.PaidAmount);
        Assert.Equal(60m, partiallyPaid.OutstandingAmount);
        Assert.Equal("PartiallyPaid", partiallyPaid.Status);

        var second = await billing.RecordPaymentAsync(invoice.Id,
            Payment("PAY-002", 60m, "TX-002"), null, CancellationToken.None);

        Assert.Equal("Completed", second.Status);
        var paid = await db.Invoices.SingleAsync(x => x.Id == invoice.Id);
        Assert.Equal(100m, paid.PaidAmount);
        Assert.Equal(0m, paid.OutstandingAmount);
        Assert.Equal("Paid", paid.Status);
    }

    [Fact]
    public async Task OverpaymentIsRejectedWithoutChangingInvoiceOrPayments()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, invoice) = CreateInvoice();
        db.AddRange(customer, invoice);
        await db.SaveChangesAsync();

        var billing = new BillingService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.RecordPaymentAsync(
            invoice.Id, Payment("PAY-OVER", 100.01m, "TX-OVER"), null, CancellationToken.None));

        var unchanged = await db.Invoices.SingleAsync(x => x.Id == invoice.Id);
        Assert.Equal(0m, unchanged.PaidAmount);
        Assert.Equal("Issued", unchanged.Status);
        Assert.Empty(await db.Payments.ToListAsync());
    }

    [Theory]
    [InlineData(10.001)]
    [InlineData(10000000000000000.00)]
    public async Task PaymentAmountOutsideDatabasePrecisionIsRejected(decimal amount)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, invoice) = CreateInvoice();
        db.AddRange(customer, invoice);
        await db.SaveChangesAsync();

        var billing = new BillingService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.RecordPaymentAsync(
            invoice.Id, Payment("PAY-PRECISION", amount, "TX-PRECISION"), null, CancellationToken.None));

        var unchanged = await db.Invoices.SingleAsync(x => x.Id == invoice.Id);
        Assert.Equal(0m, unchanged.PaidAmount);
        Assert.Empty(await db.Payments.ToListAsync());
    }

    [Fact]
    public async Task OverlongTransactionReferenceIsRejectedBeforeDatabaseWrite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, invoice) = CreateInvoice();
        db.AddRange(customer, invoice);
        await db.SaveChangesAsync();

        var billing = new BillingService(db);
        var request = Payment("PAY-LONG-REF", 10m, new string('R', 101));
        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.RecordPaymentAsync(
            invoice.Id, request, null, CancellationToken.None));

        Assert.Equal(0m, (await db.Invoices.SingleAsync(x => x.Id == invoice.Id)).PaidAmount);
        Assert.Empty(await db.Payments.ToListAsync());
    }

    [Fact]
    public async Task DuplicateTransactionReferenceIsRejectedWithoutChangingInvoice()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, invoice) = CreateInvoice();
        db.AddRange(customer, invoice);
        await db.SaveChangesAsync();

        var billing = new BillingService(db);
        await billing.RecordPaymentAsync(invoice.Id,
            Payment("PAY-FIRST", 25m, "TX-DUPLICATE"), null, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.RecordPaymentAsync(
            invoice.Id, Payment("PAY-SECOND", 25m, "TX-DUPLICATE"), null, CancellationToken.None));

        var unchanged = await db.Invoices.SingleAsync(x => x.Id == invoice.Id);
        Assert.Equal(25m, unchanged.PaidAmount);
        Assert.Equal(1, await db.Payments.CountAsync());
    }

    [Fact]
    public async Task ServiceChargeCannotBeAttachedToMultipleInvoices()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUST-CHARGE-001", CompanyName = "Charge Test Customer" };
        var serviceType = new ServiceType { ServiceCode = "ST-001", ServiceName = "Storage", Unit = "DAY" };
        var charge = new ServiceCharge
        {
            ChargeCode = "CHG-001",
            ServiceTypeId = serviceType.Id,
            CustomerId = customer.Id,
            Quantity = 1m,
            UnitPrice = 100m,
            Subtotal = 100m,
            TotalAmount = 100m,
            Currency = "VND",
            Status = "Invoiced"
        };
        var invoice1 = new Invoice { InvoiceNumber = "INV-001", CustomerId = customer.Id, InvoiceDate = DateTime.UtcNow.Date, DueDate = DateTime.UtcNow.Date.AddDays(1), TotalAmount = 100m, Currency = "VND", Status = "Issued" };
        var invoice2 = new Invoice { InvoiceNumber = "INV-002", CustomerId = customer.Id, InvoiceDate = DateTime.UtcNow.Date, DueDate = DateTime.UtcNow.Date.AddDays(1), TotalAmount = 100m, Currency = "VND", Status = "Issued" };
        db.AddRange(customer, serviceType, charge, invoice1, invoice2);
        await db.SaveChangesAsync();

        db.InvoiceDetails.Add(new InvoiceDetail { InvoiceId = invoice1.Id, ServiceChargeId = charge.Id, Description = "Storage", Quantity = 1m, UnitPrice = 100m, Subtotal = 100m, TotalAmount = 100m });
        await db.SaveChangesAsync();

        db.InvoiceDetails.Add(new InvoiceDetail { InvoiceId = invoice2.Id, ServiceChargeId = charge.Id, Description = "Storage duplicate", Quantity = 1m, UnitPrice = 100m, Subtotal = 100m, TotalAmount = 100m });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task CancelledInvoiceRejectsPaymentWithoutCreatingPayment()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var (customer, invoice) = CreateInvoice();
        invoice.Status = "Cancelled";
        db.AddRange(customer, invoice);
        await db.SaveChangesAsync();

        var billing = new BillingService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.RecordPaymentAsync(
            invoice.Id, Payment("PAY-CANCEL", 10m, "TX-CANCEL"), null, CancellationToken.None));

        Assert.Equal(0m, (await db.Invoices.SingleAsync(x => x.Id == invoice.Id)).PaidAmount);
        Assert.Empty(await db.Payments.ToListAsync());
    }

    private static (Customer Customer, Invoice Invoice) CreateInvoice()
    {
        var customer = new Customer { CustomerCode = "CUST-BILL-001", CompanyName = "Billing Test Customer" };
        var invoice = new Invoice
        {
            InvoiceNumber = "INV-BILL-001",
            CustomerId = customer.Id,
            InvoiceDate = DateTime.UtcNow.Date,
            DueDate = DateTime.UtcNow.Date.AddDays(30),
            Subtotal = 100m,
            TotalAmount = 100m,
            Currency = "VND",
            Status = "Issued"
        };
        return (customer, invoice);
    }

    private static RecordPaymentRequest Payment(string code, decimal amount, string transactionReference) =>
        new(code, amount, "BankTransfer", transactionReference, "VND", DateTime.UtcNow, null);
}
