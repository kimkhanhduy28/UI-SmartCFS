namespace UI.SmartCFS.Domain.Entities.Outbound;

public class CargoHandover
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string HandoverCode { get; set; } = string.Empty;

    public Guid OutboundOrderId { get; set; }

    public string RecipientName { get; set; } = string.Empty;
    public string? RecipientPhone { get; set; }
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }

    public DateTime? HandoverDate { get; set; }

    public string Status { get; set; } = "Pending";

    public Guid? HandedOverBy { get; set; }
    public string? SignatureReference { get; set; }
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}