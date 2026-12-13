namespace EHealth.PatientApi.Models;

// A free-text entry of the patient's personal health record, e.g. "Had a kidney test at Lab B last week."
public class PhrNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PatientId { get; set; } = default!;
    public string Text { get; set; } = default!;
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}
