using EHealth.PatientApi.Data;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

// Personal health record (PHR) entries given out to outside requesters, only with an MFSSIA access token
// (see MfssiaAccessToken). Same contract as the PHR mock of the agent evaluation: GET /phr-records?patientDid=...
// The PHR here holds the allergies the patient reported.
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

                var allergies = await db.AllergyRecords
                    .Where(a => a.PatientId == patientId)
                    .OrderByDescending(a => a.RecordedAt)
                    .ToListAsync();

                return Results.Ok(MfssiaAccessToken.Response(config, patientDid, allergies.Select(a => (object)new
                {
                    type = "allergy",
                    substance = a.Substance,
                    code = a.SnomedCode,
                    codeSystem = "SNOMED-CT",
                    recordTime = MfssiaAccessToken.Iso(a.RecordedAt),
                })));
            })
            .RequireAuthorization(MfssiaAccessToken.Policy)
            .WithTags("External access (MFSSIA access token)");
    }
}
