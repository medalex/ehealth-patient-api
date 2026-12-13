namespace EHealth.PatientApi.Models;

// A document the patient uploaded to their personal health record: a PDF, kept whole, e.g. a lab report
// they brought from a laboratory they visited on their own.
public class PhrDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PatientId { get; set; } = default!;
    public string Title { get; set; } = default!;
    public string FileName { get; set; } = default!;
    public string ContentType { get; set; } = "application/pdf";
    public long Size { get; set; }
    public byte[] Content { get; set; } = default!;
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}
