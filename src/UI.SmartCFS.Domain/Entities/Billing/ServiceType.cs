namespace UI.SmartCFS.Domain.Entities.Billing;

public class ServiceType
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ServiceCode { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal DefaultUnitPrice { get; set; }

    public string Unit { get; set; } = "JOB";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}