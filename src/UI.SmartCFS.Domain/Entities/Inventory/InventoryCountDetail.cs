namespace UI.SmartCFS.Domain.Entities.Inventory;

public class InventoryCountDetail
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid InventoryCountId { get; set; }
    public Guid CargoId { get; set; }
    public Guid LocationId { get; set; }

    public decimal SystemQuantity { get; set; }
    public decimal ActualQuantity { get; set; }

    public decimal Difference =>
        ActualQuantity - SystemQuantity;

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}