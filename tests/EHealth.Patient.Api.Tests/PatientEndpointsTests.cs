using System.Net;
using System.Net.Http.Json;
using EHealth.PatientApi.Models;
using EHealth.PatientApi.Tests.Helpers;

namespace EHealth.PatientApi.Tests;

public class PatientEndpointsTests : IDisposable
{
    private readonly TestFactory _factory = new();
    private readonly HttpClient _client;
    private const string PatientId = "did:mfssia:patient:00000000-0000-0000-0000-000000000001";

    public PatientEndpointsTests()
    {
        _client = _factory.CreateSignedInClient();
    }

    [Fact]
    public async Task GetPatients_ReturnsTheOwnRecordOnly()
    {
        _factory.RegisterPatient("j.doe");

        var response = await _client.GetAsync("/api/patients");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var patients = await response.Content.ReadFromJsonAsync<List<Patient>>();
        Assert.NotNull(patients);
        Assert.Single(patients);
        Assert.Equal("Carter", patients[0].LastName);
    }

    [Fact]
    public async Task GetPatient_OwnId_ReturnsPatient()
    {
        var response = await _client.GetAsync($"/api/patients/{PatientId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var patient = await response.Content.ReadFromJsonAsync<Patient>();
        Assert.Equal("Emily", patient!.FirstName);
    }

    [Fact]
    public async Task GetPatient_AnotherPatient_IsForbidden()
    {
        var (_, other) = _factory.RegisterPatient("j.doe");

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/patients/{other}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/patients/{PatientDid.New()}")).StatusCode);
    }

    [Fact]
    public async Task PutPatient_AnotherPatient_IsForbidden()
    {
        var (_, other) = _factory.RegisterPatient("j.doe");

        var response = await _client.PutAsJsonAsync($"/api/patients/{other}", new Patient
        {
            FirstName = "Changed", LastName = "Changed", Email = "x@example.com",
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PostPatient_IsNotThere_RegistrationIsTheWayIn()
    {
        var response = await _client.PostAsJsonAsync("/api/patients", new Patient
        {
            FirstName = "John", LastName = "Doe", Email = "john.doe@example.com",
        });

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task DeletePatient_OwnId_ClosesThePhr()
    {
        var response = await _client.DeleteAsync($"/api/patients/{PatientId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var login = await _factory.CreateClient().PostAsJsonAsync("/auth/login", new { login = "e.carter", password = "demo" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task DeletePatient_AnotherPatient_IsForbidden()
    {
        var (_, other) = _factory.RegisterPatient("j.doe");

        var response = await _client.DeleteAsync($"/api/patients/{other}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
