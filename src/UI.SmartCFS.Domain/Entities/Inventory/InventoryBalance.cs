namespace UI.SmartCFS.Domain.Entities.Inventory;

public class InventoryBalance
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CargoId { get; set; }
    public Guid LocationId { get; set; }

    public decimal QuantityOnHand { get; set; }
    public decimal QuantityReserved { get; set; }

    public decimal QuantityAvailable =>
        QuantityOnHand - QuantityReserved;

    public string Status { get; set; } = "Available";

    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}