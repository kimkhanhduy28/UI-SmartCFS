namespace UI.SmartCFS.Domain.Entities.Documents;

public class DocumentVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CargoDocumentId { get; set; }

    public int VersionNumber { get; set; }

    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;

    public long? FileSize { get; set; }
    public string? FileType { get; set; }

    public string? ChangeDescription { get; set; }

    public Guid? UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}