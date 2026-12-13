namespace EHealth.PatientApi.Models;

public enum Gender { Male, Female, Other }

public class Patient
{
    public string Id { get; set; } = PatientDid.New(); // see PatientDid
    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public DateOnly DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public string Email { get; set; } = default!;
}
