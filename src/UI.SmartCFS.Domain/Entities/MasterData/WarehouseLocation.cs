namespace UI.SmartCFS.Domain.Entities.MasterData;

public class WarehouseLocation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ZoneId { get; set; }

    public string LocationCode { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal? MaxWeight { get; set; }

    public decimal? MaxVolume { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public WarehouseZone Zone { get; set; } = null!;
}