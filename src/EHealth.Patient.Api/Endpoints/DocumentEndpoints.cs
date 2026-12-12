using System.Security.Claims;
using EHealth.PatientApi.Data;
using EHealth.PatientApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

// The documents of the patient signed in (see UiAccessToken): PDFs they upload to their PHR, kept whole.
// Only their own; a document is always the signed-in patient's. The list gives no content; the file is
// taken one at a time.
public static class DocumentEndpoints
{
    public const string PdfContentType = "application/pdf";
    public const long MaxBytes = 10 * 1024 * 1024;

    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/documents").WithTags("Documents")
            .RequireAuthorization(UiAccessToken.Policy);

        group.MapGet("/", async (ClaimsPrincipal user, AppDbContext db) =>
        {
            var own = UiAccessToken.PatientId(user);
            return await db.PhrDocuments
                .Where(d => d.PatientId == own)
                .OrderByDescending(d => d.RecordedAt)
                .Select(d => new { d.Id, d.Title, d.FileName, d.ContentType, d.Size, d.RecordedAt })
                .ToListAsync();
        });

        // multipart/form-data: file (a PDF), title (optional; the file name without extension by default).
        // The request carries a bearer token, not a cookie, so there is no forgery to guard against.
        group.MapPost("/", async (IFormFile? file, [FromForm] string? title, ClaimsPrincipal user, AppDbContext db) =>
            {
                if (file is null || file.Length == 0)
                    return Results.BadRequest(new { error = "A PDF file is required" });
                if (file.Length > MaxBytes)
                    return Results.BadRequest(new { error = $"The file is larger than {MaxBytes / (1024 * 1024)} MB" });

                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer);
                var content = buffer.ToArray();
                if (!IsPdf(content))
                    return Results.BadRequest(new { error = "The file is not a PDF" });

                var fileName = Path.GetFileName(file.FileName);
                var created = new PhrDocument
                {
                    PatientId = UiAccessToken.PatientId(user),
                    Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(fileName) : title.Trim(),
                    FileName = fileName,
                    ContentType = PdfContentType,
                    Size = content.Length,
                    Content = content,
                    RecordedAt = DateTime.UtcNow,
                };
                db.PhrDocuments.Add(created);
                await db.SaveChangesAsync();
                return Results.Created($"/api/documents/{created.Id}", new
                {
                    created.Id, created.Title, created.FileName, created.ContentType, created.Size, created.RecordedAt,
                });
            })
            .DisableAntiforgery();

        group.MapGet("/{id:guid}/file", async (Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            // A document of another patient is not found, as if it were not there.
            var own = UiAccessToken.PatientId(user);
            var document = await db.PhrDocuments.FirstOrDefaultAsync(d => d.Id == id && d.PatientId == own);
            return document is null
                ? Results.NotFound()
                : Results.File(document.Content, document.ContentType, document.FileName);
        });

        group.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            var own = UiAccessToken.PatientId(user);
            var document = await db.PhrDocuments.FirstOrDefaultAsync(d => d.Id == id && d.PatientId == own);
            if (document is null) return Results.NotFound();
            db.PhrDocuments.Remove(document);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    // A PDF starts with "%PDF-".
    public static bool IsPdf(byte[] content) =>
        content.Length >= 5 && content[0] == '%' && content[1] == 'P' && content[2] == 'D' && content[3] == 'F' && content[4] == '-';
}
