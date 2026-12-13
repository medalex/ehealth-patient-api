using System.Net;
using System.Net.Http.Json;
using EHealth.PatientApi.Models;
using EHealth.PatientApi.Tests.Helpers;

namespace EHealth.PatientApi.Tests;

public class AllergyEndpointsTests : IDisposable
{
    private readonly TestFactory _factory = new();
    private readonly HttpClient _client;
    private const string PatientId = "did:mfssia:patient:00000000-0000-0000-0000-000000000001";

    public AllergyEndpointsTests()
    {
        _client = _factory.CreateSignedInClient();
    }

    [Fact]
    public async Task GetAllergies_NoOrg_ReturnsRecords()
    {
        // No allergies are seeded — add one, then read it back.
        await _client.PostAsJsonAsync("/api/allergies", new AllergyRecord
        {
            PatientId = PatientId, Substance = "Penicillin", SnomedCode = "372687004", Source = "Patient PHR"
        });

        var response = await _client.GetAsync($"/api/allergies/patient/{PatientId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var records = await response.Content.ReadFromJsonAsync<List<AllergyRecord>>();
        Assert.NotNull(records);
        Assert.Contains(records, r => r.Substance == "Penicillin");
    }

    [Fact]
    public async Task GetAllergies_AnotherPatient_IsForbidden()
    {
        var response = await _client.GetAsync($"/api/allergies/patient/{PatientDid.New()}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllergies_WithValidConsent_ReturnsAllergies()
    {
        // Patient grants consent to hospital-1 and records an allergy (nothing is seeded).
        await _client.PostAsJsonAsync("/api/consents",
            new DataConsent { PatientId = PatientId, OrganizationId = "hospital-1" });
        await _client.PostAsJsonAsync("/api/allergies", new AllergyRecord
        {
            PatientId = PatientId, Substance = "Penicillin", SnomedCode = "372687004", Source = "Patient PHR"
        });

        var response = await _client.GetAsync(
            $"/api/allergies/patient/{PatientId}?orgId=hospital-1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var records = await response.Content.ReadFromJsonAsync<List<AllergyRecord>>();
        Assert.NotEmpty(records!);
    }

    [Fact]
    public async Task GetAllergies_WithoutConsent_ReturnsForbidden()
    {
        var response = await _client.GetAsync(
            $"/api/allergies/patient/{PatientId}?orgId=unknown-org");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PostAllergy_CreatesRecord()
    {
        var newAllergy = new AllergyRecord
        {
            PatientId = PatientId,
            Substance = "Aspirin",
            SnomedCode = "293586001",
            Source = "Patient PHR"
        };

        var response = await _client.PostAsJsonAsync("/api/allergies", newAllergy);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<AllergyRecord>();
        Assert.Equal("Aspirin", created!.Substance);
        Assert.NotEqual(Guid.Empty, created.Id);
    }

    [Fact]
    public async Task PostAllergy_WithoutPatientId_IsTheOwnPatients()
    {
        var response = await _client.PostAsJsonAsync("/api/allergies",
            new { Substance = "Aspirin", SnomedCode = "293586001", Source = "Patient PHR" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(PatientId, (await response.Content.ReadFromJsonAsync<AllergyRecord>())!.PatientId);
    }

    [Fact]
    public async Task PostAllergy_ForAnotherPatient_IsForbidden()
    {
        var response = await _client.PostAsJsonAsync("/api/allergies", new AllergyRecord
        {
            PatientId = PatientDid.New(), Substance = "Aspirin", SnomedCode = "293586001", Source = "Patient PHR"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteAllergy_KnownId_ReturnsNoContent()
    {
        // Nothing is seeded — create an allergy, then delete it.
        var created = await (await _client.PostAsJsonAsync("/api/allergies", new AllergyRecord
        {
            PatientId = PatientId, Substance = "Aspirin", SnomedCode = "293586001", Source = "Patient PHR"
        })).Content.ReadFromJsonAsync<AllergyRecord>();

        var response = await _client.DeleteAsync($"/api/allergies/{created!.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteAllergy_OfAnotherPatient_IsNotFound()
    {
        var created = await (await _client.PostAsJsonAsync("/api/allergies", new AllergyRecord
        {
            PatientId = PatientId, Substance = "Aspirin", SnomedCode = "293586001", Source = "Patient PHR"
        })).Content.ReadFromJsonAsync<AllergyRecord>();
        var (other, _) = _factory.RegisterPatient("j.doe");

        var response = await other.DeleteAsync($"/api/allergies/{created!.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single((await _client.GetFromJsonAsync<List<AllergyRecord>>($"/api/allergies/patient/{PatientId}"))!);
    }

    [Fact]
    public async Task DeleteAllergy_UnknownId_ReturnsNotFound()
    {
        var response = await _client.DeleteAsync($"/api/allergies/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
