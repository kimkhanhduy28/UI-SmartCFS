namespace UI.SmartCFS.Domain.Entities.Billing;

public class ServiceRate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ServiceTypeId { get; set; }

    public string RateCode { get; set; } = string.Empty;
    public string? CustomerType { get; set; }

    public decimal UnitPrice { get; set; }
    public string Currency { get; set; } = "VND";

    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}