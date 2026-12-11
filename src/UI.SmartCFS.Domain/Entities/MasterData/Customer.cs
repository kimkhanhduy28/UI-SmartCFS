namespace UI.SmartCFS.Domain.Entities.MasterData;

public class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string CustomerCode { get; set; } = string.Empty;

    public string CompanyName { get; set; } = string.Empty;

    public string? TaxCode { get; set; }

    public string? ContactPerson { get; set; }

    public string? Email { get; set; }

    public string? PhoneNumber { get; set; }

    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}