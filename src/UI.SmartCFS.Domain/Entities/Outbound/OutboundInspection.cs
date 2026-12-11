namespace UI.SmartCFS.Domain.Entities.Outbound;

public class OutboundInspection
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string InspectionCode { get; set; } = string.Empty;

    public Guid OutboundOrderId { get; set; }
    public Guid CargoId { get; set; }

    public decimal ExpectedQuantity { get; set; }
    public decimal ActualQuantity { get; set; }

    public string Condition { get; set; } = "Good";

    public bool IsPassed { get; set; }

    public string Status { get; set; } = "Pending";

    public Guid? InspectedBy { get; set; }
    public DateTime? InspectedAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}