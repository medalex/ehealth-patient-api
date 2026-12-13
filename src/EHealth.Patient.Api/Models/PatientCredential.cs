namespace EHealth.PatientApi.Models;

// Sign-in credentials of a patient, kept apart from the patient record and linked to it by PatientId: the login
// and the password hash (PBKDF2, as PasswordHasher makes it). No endpoint returns them.
public class PatientCredential
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PatientId { get; set; } = default!;
    public string Login { get; set; } = default!;
    public string PasswordHash { get; set; } = default!;
}
