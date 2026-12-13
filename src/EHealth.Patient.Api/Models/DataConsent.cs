namespace EHealth.PatientApi.Models;

public class DataConsent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? PatientId { get; set; }
    public string OrganizationId { get; set; } = default!; // e.g. "hospital-1"
    // Whose records the consent opens to the organization: the custodian that holds them, e.g. "lab-1". Not given
    // when granting, it is the organization itself (its own records of the patient).
    public string? CustodianId { get; set; }
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public string? DkgUal { get; set; } // UAL of the DataSharingConsent asset anchored in DKG
}
