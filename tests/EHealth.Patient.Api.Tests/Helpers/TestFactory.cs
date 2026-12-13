using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EHealth.PatientApi.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EHealth.PatientApi.Tests.Helpers;

public class TestFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public TestFactory()
    {
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var toRemove = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>))
                .ToList();
            foreach (var d in toRemove)
                services.Remove(d);

            // Reuse the same open connection so :memory: DB persists across requests
            services.AddDbContext<AppDbContext>(opt =>
                opt.UseSqlite(_connection));
        });
    }

    // A client signed in as the seeded patient Emily Carter (demo password), sending her access token with
    // every request.
    public HttpClient CreateSignedInClient() =>
        Authorized(CreateClient().PostAsJsonAsync("/auth/login", new { login = "e.carter", password = "demo" })
            .GetAwaiter().GetResult(), out _);

    // A client signed in as a patient who has just registered, and the id of that patient.
    public (HttpClient Client, string PatientId) RegisterPatient(string login)
    {
        var client = Authorized(CreateClient().PostAsJsonAsync("/auth/register", new
        {
            login, password = "secret", firstName = "John", lastName = "Doe",
            dateOfBirth = "1990-01-01", gender = 0, email = "john.doe@example.com",
        }).GetAwaiter().GetResult(), out var patientId);
        return (client, patientId);
    }

    private HttpClient Authorized(HttpResponseMessage response, out string patientId)
    {
        response.EnsureSuccessStatusCode();
        var body = response.Content.ReadFromJsonAsync<JsonElement>().GetAwaiter().GetResult();
        patientId = body.GetProperty("patient").GetProperty("id").GetString()!;
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
