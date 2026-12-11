namespace UI.SmartCFS.Domain.Entities.Inbound;

public class Container
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ContainerNumber { get; set; } = string.Empty;

    public string ContainerType { get; set; } = string.Empty;

    public decimal? MaxWeight { get; set; }

    public string? SealNumber { get; set; }

    public string Status { get; set; } = "Expected";

    public DateTime? ArrivalDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}