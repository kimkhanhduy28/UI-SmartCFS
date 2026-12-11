namespace UI.SmartCFS.Domain.Entities.Outbound;

public class OutboundOrderDetail
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OutboundOrderId { get; set; }
    public Guid CargoId { get; set; }

    public decimal RequestedQuantity { get; set; }
    public decimal ApprovedQuantity { get; set; }
    public decimal ReleasedQuantity { get; set; }

    public string Unit { get; set; } = "PCS";

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}