namespace UI.SmartCFS.Domain.Entities.Billing;

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string PaymentCode { get; set; } = string.Empty;

    public Guid InvoiceId { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = string.Empty;

    public string TransactionReference { get; set; } = string.Empty;

    public string Currency { get; set; } = "VND";

    public string Status { get; set; } = "Pending";

    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;

    public Guid? ReceivedBy { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}