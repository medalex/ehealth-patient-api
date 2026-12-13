using System.Net;
using System.Net.Http.Json;
using EHealth.PatientApi.Models;
using EHealth.PatientApi.Tests.Helpers;

namespace EHealth.PatientApi.Tests;

public class ConsentEndpointsTests : IDisposable
{
    private readonly TestFactory _factory = new();
    private readonly HttpClient _client;
    private const string PatientId = "did:mfssia:patient:00000000-0000-0000-0000-000000000001";

    public ConsentEndpointsTests()
    {
        _client = _factory.CreateSignedInClient();
    }

    [Fact]
    public async Task GetConsents_NoneSeeded_ReturnsEmpty()
    {
        // No consents are seeded — the patient starts having granted none.
        var response = await _client.GetAsync($"/api/consents/patient/{PatientId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var consents = await response.Content.ReadFromJsonAsync<List<DataConsent>>();
        Assert.NotNull(consents);
        Assert.Empty(consents);
    }

    [Fact]
    public async Task GetConsents_AnotherPatient_IsForbidden()
    {
        var response = await _client.GetAsync($"/api/consents/patient/{PatientDid.New()}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PostConsent_CreatesConsent()
    {
        var newConsent = new DataConsent
        {
            PatientId = PatientId,
            OrganizationId = "lab-1"
        };

        var response = await _client.PostAsJsonAsync("/api/consents", newConsent);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<DataConsent>();
        Assert.Equal("lab-1", created!.OrganizationId);
        Assert.NotEqual(Guid.Empty, created.Id);
    }

    [Fact]
    public async Task PostConsent_WithoutCustodian_OpensTheOrganizationsOwnRecords()
    {
        var response = await _client.PostAsJsonAsync("/api/consents", new { OrganizationId = "hospital-1" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("hospital-1", (await response.Content.ReadFromJsonAsync<DataConsent>())!.CustodianId);
    }

    [Fact]
    public async Task PostConsent_WithCustodian_KeepsIt()
    {
        var response = await _client.PostAsJsonAsync("/api/consents",
            new { OrganizationId = "hospital-1", CustodianId = "lab-1" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<DataConsent>();
        Assert.Equal("hospital-1", created!.OrganizationId);
        Assert.Equal("lab-1", created.CustodianId);
    }

    [Fact]
    public async Task PostConsent_WithoutPatientId_IsTheOwnPatients()
    {
        var response = await _client.PostAsJsonAsync("/api/consents", new { OrganizationId = "lab-1" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(PatientId, (await response.Content.ReadFromJsonAsync<DataConsent>())!.PatientId);
    }

    [Fact]
    public async Task PostConsent_ForAnotherPatient_IsForbidden()
    {
        var response = await _client.PostAsJsonAsync("/api/consents",
            new DataConsent { PatientId = PatientDid.New(), OrganizationId = "lab-1" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteConsent_KnownId_ReturnsNoContent()
    {
        // Grant a consent first (none are seeded), then delete it.
        var created = await (await _client.PostAsJsonAsync("/api/consents",
            new DataConsent { PatientId = PatientId, OrganizationId = "hospital-1" }))
            .Content.ReadFromJsonAsync<DataConsent>();

        var response = await _client.DeleteAsync($"/api/consents/{created!.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteConsent_OfAnotherPatient_IsNotFound()
    {
        var created = await (await _client.PostAsJsonAsync("/api/consents",
            new DataConsent { PatientId = PatientId, OrganizationId = "hospital-1" }))
            .Content.ReadFromJsonAsync<DataConsent>();
        var (other, _) = _factory.RegisterPatient("j.doe");

        var response = await other.DeleteAsync($"/api/consents/{created!.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteConsent_UnknownId_ReturnsNotFound()
    {
        var response = await _client.DeleteAsync($"/api/consents/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CheckConsent_StaysOpen_ForTheServicesThatAsk()
    {
        await _client.PostAsJsonAsync("/api/consents", new DataConsent { PatientId = PatientId, OrganizationId = "lab-1" });
        var anonymous = _factory.CreateClient();

        var granted = await anonymous.GetAsync($"/api/consents/check?patientId={PatientId}&organizationId=lab-1");
        var refused = await anonymous.GetAsync($"/api/consents/check?patientId={PatientId}&organizationId=lab-2");

        Assert.Equal(HttpStatusCode.OK, granted.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
