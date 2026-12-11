namespace UI.SmartCFS.Domain.Entities.Inspection;

public class CargoInspection
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string InspectionCode { get; set; } = string.Empty;

    public Guid CargoId { get; set; }
    public Guid? InboundReceiptId { get; set; }

    public string InspectionType { get; set; } = "Inbound";

    public decimal ExpectedQuantity { get; set; }
    public decimal ActualQuantity { get; set; }

    public string Condition { get; set; } = "Good";

    public bool HasDamage { get; set; }
    public string? DamageDescription { get; set; }

    public string Status { get; set; } = "Pending";

    public Guid? InspectedBy { get; set; }
    public DateTime? InspectedAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}