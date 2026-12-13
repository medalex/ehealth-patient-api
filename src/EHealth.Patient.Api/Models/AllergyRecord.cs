namespace EHealth.PatientApi.Models;

public class AllergyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? PatientId { get; set; }
    public string Substance { get; set; } = default!;  // e.g. "Penicillin"
    public string SnomedCode { get; set; } = default!; // e.g. "372687004"
    public string Source { get; set; } = default!;     // Patient PHR / hospital / lab
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public string? DkgUal { get; set; }
}
