namespace UI.SmartCFS.Domain.Entities.Inventory;

public class InventoryCount
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string CountCode { get; set; } = string.Empty;

    public Guid WarehouseId { get; set; }
    public Guid? LocationId { get; set; }

    public DateTime CountDate { get; set; } = DateTime.UtcNow;

    public string Status { get; set; } = "Pending";

    public Guid? CreatedBy { get; set; }
    public Guid? ApprovedBy { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}