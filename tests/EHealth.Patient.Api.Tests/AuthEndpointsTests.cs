using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EHealth.PatientApi.Data;
using EHealth.PatientApi.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EHealth.PatientApi.Tests;

public class AuthEndpointsTests : IDisposable
{
    private readonly TestFactory _factory = new();
    private readonly HttpClient _client;

    public AuthEndpointsTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    private Task<HttpResponseMessage> Login(string? login, string? password) =>
        _client.PostAsJsonAsync("/auth/login", new { login, password });

    private Task<HttpResponseMessage> Register(object request) =>
        _client.PostAsJsonAsync("/auth/register", request);

    [Fact]
    public async Task RightCredentials_GiveATokenForThePatient()
    {
        var response = await Login("e.carter", "demo");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Bearer", body.GetProperty("tokenType").GetString());
        Assert.Equal(30 * 60, body.GetProperty("expiresIn").GetInt32());
        Assert.Equal("Carter", body.GetProperty("patient").GetProperty("lastName").GetString());
        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());
        Assert.Equal("did:mfssia:patient:00000000-0000-0000-0000-000000000001", token.Subject);
        Assert.Equal(UiAccessToken.Issuer, token.Issuer);
        Assert.Equal([UiAccessToken.Audience], token.Audiences);
        Assert.Equal("at+jwt", token.Typ);
        Assert.Equal("ES256", token.Alg);
    }

    [Fact]
    public async Task WrongPassword_IsUnauthorized()
    {
        var response = await Login("e.carter", "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_credentials",
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
    }

    [Fact]
    public async Task UnknownLogin_IsUnauthorized()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("nobody", "demo")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(null, null)).StatusCode);
    }

    [Fact]
    public async Task Register_OpensAPhrForThePatient_AndSignsThemIn()
    {
        var response = await Register(new
        {
            login = "j.doe", password = "secret", firstName = "John", lastName = "Doe",
            dateOfBirth = "1990-01-01", gender = 0, email = "john.doe@example.com",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("patient").GetProperty("id").GetString();
        Assert.True(PatientDid.IsValid(id));
        Assert.Equal(id, new JsonWebToken(body.GetProperty("accessToken").GetString()).Subject);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        var own = await client.GetFromJsonAsync<JsonElement>($"/api/patients/{id}");
        Assert.Equal("Doe", own.GetProperty("lastName").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Login("j.doe", "secret")).StatusCode);
    }

    [Fact]
    public async Task Register_WithATakenLogin_IsAConflict()
    {
        var response = await Register(new { login = "e.carter", password = "other", firstName = "Eve", lastName = "Carter" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("e.carter", "other")).StatusCode);
    }

    [Fact]
    public async Task Register_WithoutLoginPasswordOrName_IsABadRequest()
    {
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Register(new { password = "secret", firstName = "John", lastName = "Doe" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Register(new { login = "j.doe", firstName = "John", lastName = "Doe" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Register(new { login = "j.doe", password = "secret" })).StatusCode);
    }

    [Fact]
    public void CredentialsAreKeptApartFromThePatient()
    {
        _factory.RegisterPatient("j.doe");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var credentials = db.PatientCredentials.ToList();
        Assert.Equal(2, credentials.Count);
        Assert.All(credentials, c => Assert.Contains(db.Patients, p => p.Id == c.PatientId));
        Assert.All(credentials, c => Assert.DoesNotContain(c.PasswordHash, new[] { "demo", "secret" }));
    }

    [Fact]
    public async Task InternalEndpoints_WithoutToken_AreUnauthorized()
    {
        var id = "did:mfssia:patient:00000000-0000-0000-0000-000000000001";
        foreach (var path in new[] { "/api/patients", $"/api/allergies/patient/{id}", $"/api/consents/patient/{id}" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task InternalEndpoints_WithAForgedToken_AreUnauthorized()
    {
        var token = (await (await Login("e.carter", "demo")).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("accessToken").GetString()!;
        var forged = token[..token.LastIndexOf('.')] + "." + Base64UrlEncoder.Encode(new byte[64]);
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/patients");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", forged);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
