namespace UI.SmartCFS.Domain.Entities.Outbound;

public class CargoReleaseCheck
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string CheckCode { get; set; } = string.Empty;

    public Guid OutboundOrderId { get; set; }
    public Guid CargoId { get; set; }

    public bool CustomsCleared { get; set; }
    public bool DocumentsVerified { get; set; }
    public bool PaymentCompleted { get; set; }
    public bool CargoNotOnHold { get; set; }

    public bool IsReleased =>
        CustomsCleared &&
        DocumentsVerified &&
        PaymentCompleted &&
        CargoNotOnHold;

    public string Status { get; set; } = "Pending";

    public Guid? CheckedBy { get; set; }
    public DateTime? CheckedAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}