namespace UI.SmartCFS.Domain.Entities.Inspection;

public class CargoHold
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string HoldCode { get; set; } = string.Empty;

    public Guid CargoId { get; set; }
    public Guid? CargoDiscrepancyId { get; set; }

    public string HoldReason { get; set; } = string.Empty;

    public string Status { get; set; } = "Active";

    public Guid? HeldBy { get; set; }
    public DateTime HeldAt { get; set; } = DateTime.UtcNow;

    public Guid? ReleasedBy { get; set; }
    public DateTime? ReleasedAt { get; set; }

    public string? ReleaseNotes { get; set; }
    public string? Notes { get; set; }
}