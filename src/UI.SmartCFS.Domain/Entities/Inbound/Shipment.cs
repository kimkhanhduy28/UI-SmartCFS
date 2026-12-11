namespace UI.SmartCFS.Domain.Entities.Inbound;

public class Shipment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ShipmentCode { get; set; } = string.Empty;

    public Guid CustomerId { get; set; }

    public string? Description { get; set; }

    public string CargoType { get; set; } = "LCL";

    public string Status { get; set; } = "Expected";

    public DateTime? ExpectedArrival { get; set; }

    public DateTime? ActualArrival { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}