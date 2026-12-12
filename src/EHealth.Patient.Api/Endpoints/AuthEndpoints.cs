using EHealth.PatientApi.Data;
using EHealth.PatientApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

// Sign-in of a patient to their PHR. Both give the access token for the /api endpoints (see UiAccessToken):
//   POST /auth/register {login, password, firstName, lastName, dateOfBirth, gender, email}: the patient opens
//     their PHR; it is the only way a patient record comes to be
//   POST /auth/login {login, password}: an unknown login and a wrong password get the same 401
public static class AuthEndpoints
{
    private static readonly PasswordHasher<PatientCredential> Hasher = new();

    // Checked when the login is unknown, so that the answer takes as long as for a known one.
    private static readonly string NoSuchPasswordHash = Hasher.HashPassword(new PatientCredential(), Guid.NewGuid().ToString());

    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/auth").WithTags("Sign-in");

        group.MapPost("/login", async (LoginRequest req, AppDbContext db, UiSigningKey key, IConfiguration config) =>
        {
            var credential = string.IsNullOrEmpty(req.Login)
                ? null
                : await db.PatientCredentials.FirstOrDefaultAsync(c => c.Login == req.Login);
            var verified = Hasher.VerifyHashedPassword(credential ?? new PatientCredential(),
                credential?.PasswordHash ?? NoSuchPasswordHash, req.Password ?? "");
            var patient = credential is not null && verified != PasswordVerificationResult.Failed
                ? await db.Patients.FindAsync(credential.PatientId)
                : null;
            if (patient is null)
                return Results.Json(new { error = "invalid_credentials" }, statusCode: StatusCodes.Status401Unauthorized);

            return Results.Ok(Session(key, patient, config));
        });

        group.MapPost("/register", async (RegisterRequest req, AppDbContext db, UiSigningKey key, IConfiguration config) =>
        {
            if (string.IsNullOrWhiteSpace(req.Login) || string.IsNullOrEmpty(req.Password))
                return Results.BadRequest(new { error = "Login and password are required" });
            if (string.IsNullOrWhiteSpace(req.FirstName) || string.IsNullOrWhiteSpace(req.LastName))
                return Results.BadRequest(new { error = "First and last name are required" });
            var login = req.Login.Trim();
            if (await db.PatientCredentials.AnyAsync(c => c.Login == login))
                return Results.Conflict(new { error = "login_taken" });

            var patient = new Patient
            {
                FirstName = req.FirstName.Trim(),
                LastName = req.LastName.Trim(),
                DateOfBirth = req.DateOfBirth ?? default,
                Gender = req.Gender ?? Gender.Other,
                Email = req.Email?.Trim() ?? "",
            };
            var credential = new PatientCredential { PatientId = patient.Id, Login = login };
            credential.PasswordHash = Hasher.HashPassword(credential, req.Password);
            db.Patients.Add(patient);
            db.PatientCredentials.Add(credential);
            await db.SaveChangesAsync();

            return Results.Created($"/api/patients/{patient.Id}", Session(key, patient, config));
        });
    }

    private static object Session(UiSigningKey key, Patient patient, IConfiguration config)
    {
        var (token, expiresIn) = UiAccessToken.Issue(key, patient.Id, $"{patient.FirstName} {patient.LastName}", config);
        return new
        {
            accessToken = token,
            tokenType = "Bearer",
            expiresIn,
            patient = new { patient.Id, patient.FirstName, patient.LastName },
        };
    }

    public record LoginRequest(string? Login, string? Password);

    public record RegisterRequest(string? Login, string? Password, string? FirstName, string? LastName,
        DateOnly? DateOfBirth, Gender? Gender, string? Email);
}
