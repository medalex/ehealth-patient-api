using System.Security.Claims;
using EHealth.PatientApi.Data;
using EHealth.PatientApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

// The patient record of the PHR owner. The patient signed in (see UiAccessToken) sees, changes and removes their
// own record only; a record comes to be at POST /auth/register.
public static class PatientEndpoints
{
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/patients").WithTags("Patients")
            .RequireAuthorization(UiAccessToken.Policy);

        group.MapGet("/", async (ClaimsPrincipal user, AppDbContext db) =>
        {
            var own = UiAccessToken.PatientId(user);
            return await db.Patients.Where(p => p.Id == own).ToListAsync();
        });

        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (id != UiAccessToken.PatientId(user)) return UiAccessToken.NotYours();
            return await db.Patients.FindAsync(id) is { } patient
                ? Results.Ok(patient)
                : Results.NotFound();
        });

        group.MapPut("/{id:guid}", async (Guid id, Patient incoming, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (id != UiAccessToken.PatientId(user)) return UiAccessToken.NotYours();
            var patient = await db.Patients.FindAsync(id);
            if (patient is null) return Results.NotFound();
            patient.FirstName = incoming.FirstName;
            patient.LastName = incoming.LastName;
            patient.DateOfBirth = incoming.DateOfBirth;
            patient.Gender = incoming.Gender;
            patient.Email = incoming.Email;
            await db.SaveChangesAsync();
            return Results.Ok(patient);
        });

        // Closes the PHR: the record and the sign-in credentials go.
        group.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (id != UiAccessToken.PatientId(user)) return UiAccessToken.NotYours();
            var patient = await db.Patients.FindAsync(id);
            if (patient is null) return Results.NotFound();
            db.Patients.Remove(patient);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
