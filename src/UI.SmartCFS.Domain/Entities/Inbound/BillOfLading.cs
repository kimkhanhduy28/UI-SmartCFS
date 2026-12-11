namespace UI.SmartCFS.Domain.Entities.Inbound;

public class BillOfLading
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string BLNumber { get; set; } = string.Empty;

    public Guid ShipmentId { get; set; }

    public string? Shipper { get; set; }

    public string? Consignee { get; set; }

    public string? NotifyParty { get; set; }

    public string? PortOfLoading { get; set; }

    public string? PortOfDischarge { get; set; }

    public DateTime? IssueDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}