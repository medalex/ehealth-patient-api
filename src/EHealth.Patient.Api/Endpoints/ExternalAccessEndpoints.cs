using EHealth.PatientApi.Data;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

// GET /records for outside requesters (see ExternalRecords). The personal health record (PHR) here keeps the
// allergies the patient reported, the patient's notes and the documents they uploaded; it holds no lab result,
// so it states its absence. A document is given whole: the PDF as base64 in content. Only patients the PHR
// knows are answered for.
public static class ExternalAccessEndpoints
{
    public static void Map(WebApplication app) => ExternalRecords.Map(app, Fetch,
        (services, patientId) => services.GetRequiredService<AppDbContext>().Patients.AnyAsync(p => p.Id == patientId));

    private static async Task<IReadOnlyList<(DateTime Time, object Record)>> Fetch(
        IServiceProvider services, string type, string patientId, string? metric, DateTime? start, DateTime? end)
    {
        var db = services.GetRequiredService<AppDbContext>();
        switch (type)
        {
            case "allergy":
            {
                var query = db.AllergyRecords.Where(a => a.PatientId == patientId);
                if (start is { } s) query = query.Where(a => a.RecordedAt >= s);
                if (end is { } e) query = query.Where(a => a.RecordedAt <= e);
                return (await query.ToListAsync())
                    .Select(a => (a.RecordedAt, (object)new
                    {
                        id = a.Id,
                        type = "allergy",
                        substance = a.Substance,
                        code = a.SnomedCode,
                        codeSystem = "SNOMED-CT",
                        recordTime = MfssiaAccessToken.Iso(a.RecordedAt),
                    }))
                    .ToList();
            }
            case "note":
            {
                var query = db.PhrNotes.Where(n => n.PatientId == patientId);
                if (start is { } s) query = query.Where(n => n.RecordedAt >= s);
                if (end is { } e) query = query.Where(n => n.RecordedAt <= e);
                return (await query.ToListAsync())
                    .Select(n => (n.RecordedAt, (object)new
                    {
                        id = n.Id,
                        type = "note",
                        text = n.Text,
                        recordTime = MfssiaAccessToken.Iso(n.RecordedAt),
                    }))
                    .ToList();
            }
            case "document":
            {
                var query = db.PhrDocuments.Where(d => d.PatientId == patientId);
                if (start is { } s) query = query.Where(d => d.RecordedAt >= s);
                if (end is { } e) query = query.Where(d => d.RecordedAt <= e);
                return (await query.ToListAsync())
                    .Select(d => (d.RecordedAt, (object)new
                    {
                        id = d.Id,
                        type = "document",
                        title = d.Title,
                        fileName = d.FileName,
                        contentType = d.ContentType,
                        recordTime = MfssiaAccessToken.Iso(d.RecordedAt),
                        content = Convert.ToBase64String(d.Content),
                    }))
                    .ToList();
            }
            default:
                return [];
        }
    }
}
