namespace UI.SmartCFS.Domain.Entities.Outbound;

public class OutboundOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string OrderCode { get; set; } = string.Empty;

    public Guid CustomerId { get; set; }

    public string? ReferenceNumber { get; set; }

    public DateTime RequestedDate { get; set; } = DateTime.UtcNow;
    public DateTime? PlannedReleaseDate { get; set; }
    public DateTime? ActualReleaseDate { get; set; }

    public string Status { get; set; } = "Pending";

    public string? Notes { get; set; }

    public Guid? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}