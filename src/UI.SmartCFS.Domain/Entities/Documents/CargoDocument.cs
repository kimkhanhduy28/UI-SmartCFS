namespace UI.SmartCFS.Domain.Entities.Documents;

public class CargoDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string DocumentCode { get; set; } = string.Empty;
    public string DocumentName { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;

    public Guid? ShipmentId { get; set; }
    public Guid? CargoId { get; set; }
    public Guid? OutboundOrderId { get; set; }

    public string? FileName { get; set; }
    public string? FilePath { get; set; }
    public string? FileType { get; set; }
    public long? FileSize { get; set; }

    public string Status { get; set; } = "Pending";
    public DateTime? ExpiryDate { get; set; }

    public Guid? UploadedBy { get; set; }
    public DateTime? UploadedAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}