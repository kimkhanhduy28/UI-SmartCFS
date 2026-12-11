namespace UI.SmartCFS.Domain.Entities.AI;

public class AIAlert
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string AlertCode { get; set; } = string.Empty;

    public Guid? AIRequestId { get; set; }

    public string AlertType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public string Severity { get; set; } = "Medium";

    public string Status { get; set; } = "Open";

    public Guid? RelatedCargoId { get; set; }
    public Guid? RelatedWarehouseId { get; set; }

    public Guid? AssignedTo { get; set; }
    public Guid? ResolvedBy { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public string? ResolutionNotes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}