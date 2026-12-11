namespace UI.SmartCFS.Domain.Entities.AI;

public class AIResult
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AIRequestId { get; set; }

    public string ResultType { get; set; } = string.Empty;

    public string? OutputData { get; set; }

    public decimal? ConfidenceScore { get; set; }

    public string? Explanation { get; set; }

    public string Status { get; set; } = "Completed";

    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}