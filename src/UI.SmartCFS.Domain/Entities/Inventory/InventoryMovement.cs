namespace UI.SmartCFS.Domain.Entities.Inventory;

public class InventoryMovement
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CargoId { get; set; }

    public Guid? FromLocationId { get; set; }
    public Guid? ToLocationId { get; set; }

    public string MovementType { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public string? ReferenceCode { get; set; }
    public string? Notes { get; set; }

    public Guid? PerformedBy { get; set; }

    public DateTime MovementDate { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
