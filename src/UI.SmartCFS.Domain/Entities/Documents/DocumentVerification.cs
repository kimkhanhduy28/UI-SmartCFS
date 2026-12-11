namespace UI.SmartCFS.Domain.Entities.Documents;

public class DocumentVerification
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CargoDocumentId { get; set; }

    public string VerificationCode { get; set; } = string.Empty;

    public bool IsValid { get; set; }

    public string Status { get; set; } = "Pending";

    public string? VerificationResult { get; set; }
    public string? RejectionReason { get; set; }

    public Guid? VerifiedBy { get; set; }
    public DateTime? VerifiedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}