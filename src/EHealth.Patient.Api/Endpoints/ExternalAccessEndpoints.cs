using EHealth.PatientApi.Data;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

// Personal health record (PHR) entries given out to outside requesters, only with an MFSSIA access token
// (see MfssiaAccessToken). Same contract as the PHR mock of the agent evaluation: GET /phr-records?patientDid=...
// The PHR here holds the allergies the patient reported and the patient's notes.
public static class ExternalAccessEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/phr-records", async (string patientDid, HttpContext http, AppDbContext db, IConfiguration config) =>
            {
                if (MfssiaAccessToken.Refuse(http, patientDid) is { } refused) return refused;
                if (!MfssiaAccessToken.TryPatientId(patientDid, out var patientId)
                    || !await db.Patients.AnyAsync(p => p.Id == patientId))
                    return Results.NotFound(new { error = "unknown_patient", patientDid });

                var allergies = await db.AllergyRecords.Where(a => a.PatientId == patientId).ToListAsync();
                var notes = await db.PhrNotes.Where(n => n.PatientId == patientId).ToListAsync();

                var records = allergies
                    .Select(a => (Time: a.RecordedAt, Record: (object)new
                    {
                        type = "allergy",
                        substance = a.Substance,
                        code = a.SnomedCode,
                        codeSystem = "SNOMED-CT",
                        recordTime = MfssiaAccessToken.Iso(a.RecordedAt),
                    }))
                    .Concat(notes.Select(n => (Time: n.RecordedAt, Record: (object)new
                    {
                        type = "note",
                        text = n.Text,
                        recordTime = MfssiaAccessToken.Iso(n.RecordedAt),
                    })))
                    .OrderByDescending(r => r.Time)
                    .Select(r => r.Record);

                return Results.Ok(MfssiaAccessToken.Response(config, patientDid, records));
            })
            .RequireAuthorization(MfssiaAccessToken.Policy)
            .WithTags("External access (MFSSIA access token)");
    }
}
