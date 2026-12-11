namespace UI.SmartCFS.Domain.Entities.Billing;

public class ServiceCharge
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ChargeCode { get; set; } = string.Empty;

    public Guid ServiceTypeId { get; set; }
    public Guid CustomerId { get; set; }

    public Guid? ShipmentId { get; set; }
    public Guid? OutboundOrderId { get; set; }

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }

    public string Currency { get; set; } = "VND";

    public string Status { get; set; } = "Pending";

    public DateTime ChargeDate { get; set; } = DateTime.UtcNow;

    public string? Description { get; set; }
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}