namespace UI.SmartCFS.Domain.Entities.AI;

public class AIRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string RequestCode { get; set; } = string.Empty;

    public string ModelName { get; set; } = string.Empty;
    public string TaskType { get; set; } = string.Empty;

    public string? InputData { get; set; }

    public string Status { get; set; } = "Pending";

    public Guid? RequestedBy { get; set; }

    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public string? ErrorMessage { get; set; }
}