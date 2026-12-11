namespace UI.SmartCFS.Domain.Entities.Inspection;

public class CargoDiscrepancy
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string DiscrepancyCode { get; set; } = string.Empty;

    public Guid CargoInspectionId { get; set; }
    public Guid CargoId { get; set; }

    public string DiscrepancyType { get; set; } = string.Empty;

    public decimal? ExpectedQuantity { get; set; }
    public decimal? ActualQuantity { get; set; }

    public string Description { get; set; } = string.Empty;

    public string Severity { get; set; } = "Medium";

    public string Status { get; set; } = "Open";

    public Guid? ReportedBy { get; set; }
    public Guid? ResolvedBy { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public string? ResolutionNotes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}