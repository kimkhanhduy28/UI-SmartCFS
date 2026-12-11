namespace UI.SmartCFS.Domain.Entities.Inbound;

public class InboundReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ReceiptCode { get; set; } = string.Empty;

    public Guid ShipmentId { get; set; }

    public Guid ContainerId { get; set; }

    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    public Guid? ReceivedBy { get; set; }

    public string Status { get; set; } = "Pending";

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}