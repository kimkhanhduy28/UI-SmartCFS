namespace UI.SmartCFS.Domain.Entities.Inbound;

public class Cargo
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string CargoCode { get; set; } = string.Empty;

    public Guid ShipmentId { get; set; }

    public string CargoName { get; set; } = string.Empty;

    public string? HSCode { get; set; }

    public string? Description { get; set; }

    public decimal Quantity { get; set; }

    public string Unit { get; set; } = "PCS";

    public decimal? GrossWeight { get; set; }

    public decimal? Volume { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}