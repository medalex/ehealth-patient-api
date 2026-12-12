using System.Security.Claims;
using EHealth.PatientApi.Data;
using EHealth.PatientApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

// The notes of the patient signed in (see UiAccessToken): free-text entries of their PHR, such as
// "Had a kidney test at Lab B last week." Only their own; a note is always the signed-in patient's.
public static class NoteEndpoints
{
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/notes").WithTags("Notes")
            .RequireAuthorization(UiAccessToken.Policy);

        group.MapGet("/", async (ClaimsPrincipal user, AppDbContext db) =>
        {
            var own = UiAccessToken.PatientId(user);
            return await db.PhrNotes
                .Where(n => n.PatientId == own)
                .OrderByDescending(n => n.RecordedAt)
                .ToListAsync();
        });

        group.MapPost("/", async (NewNote note, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(note.Text))
                return Results.BadRequest(new { error = "Text is required" });

            var created = new PhrNote
            {
                PatientId = UiAccessToken.PatientId(user),
                Text = note.Text.Trim(),
                RecordedAt = DateTime.UtcNow,
            };
            db.PhrNotes.Add(created);
            await db.SaveChangesAsync();
            return Results.Created($"/api/notes/{created.Id}", created);
        });

        group.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            // A note of another patient is not found, as if it were not there.
            var own = UiAccessToken.PatientId(user);
            var note = await db.PhrNotes.FirstOrDefaultAsync(n => n.Id == id && n.PatientId == own);
            if (note is null) return Results.NotFound();
            db.PhrNotes.Remove(note);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    public record NewNote(string? Text);
}
