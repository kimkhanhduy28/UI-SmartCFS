namespace UI.SmartCFS.Domain.Entities.Outbound;

public class PickingTask
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string TaskCode { get; set; } = string.Empty;

    public Guid OutboundOrderId { get; set; }
    public Guid CargoId { get; set; }
    public Guid LocationId { get; set; }

    public decimal RequestedQuantity { get; set; }
    public decimal PickedQuantity { get; set; }

    public string Status { get; set; } = "Pending";

    public Guid? AssignedTo { get; set; }
    public Guid? CompletedBy { get; set; }

    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}