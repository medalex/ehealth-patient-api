using System.Security.Claims;
using EHealth.PatientApi.Data;
using EHealth.PatientApi.Dkg;
using EHealth.PatientApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Endpoints;

public static class ConsentEndpoints
{
    public static void Map(WebApplication app)
    {
        // The consents of the patient signed in (see UiAccessToken): only they grant and revoke their own.
        var group = app.MapGroup("/api/consents").WithTags("Consents")
            .RequireAuthorization(UiAccessToken.Policy);

        group.MapGet("/patient/{patientId}", async (string patientId, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (patientId != UiAccessToken.PatientId(user)) return UiAccessToken.NotYours();
            return Results.Ok(await db.DataConsents
                .Where(c => c.PatientId == patientId)
                .ToListAsync());
        });

        // Check for an active consent record: 200 OK / 403 Forbidden
        // Asked server to server (the lab before it stores a result, the pharmacy), with no patient signed in,
        // so it stays open: it says only whether a consent holds.
        group.MapGet("/check", async (
            string patientId, 
            string organizationId, 
            AppDbContext db) =>
        {
            var now = DateTime.UtcNow;
            var granted = await db.DataConsents.AnyAsync(c =>
                c.PatientId == patientId &&
                c.OrganizationId == organizationId &&
                (c.ExpiresAt == null || c.ExpiresAt > now));
            return granted
                ? Results.Ok(new { granted = true })
                : Results.Json(new { granted = false, error = $"No active consent from patient {patientId} for organization {organizationId}" },
                    statusCode: 403);
        }).AllowAnonymous();

        group.MapPost("/", async (
            DataConsent consent,
            ClaimsPrincipal user,
            AppDbContext db,
            IHttpClientFactory http,
            IConfiguration config) =>
        {
            // No PatientId: the consent is the signed-in patient's.
            var own = UiAccessToken.PatientId(user);
            if (!string.IsNullOrEmpty(consent.PatientId) && consent.PatientId != own) {
                return UiAccessToken.NotYours();
            }
            consent.PatientId = own;

            if (string.IsNullOrWhiteSpace(consent.OrganizationId)) {
                return Results.BadRequest(new { error = "OrganizationId is required" });
            }
            if (string.IsNullOrWhiteSpace(consent.CustodianId)) {
                consent.CustodianId = consent.OrganizationId;
            }

            consent.Id = Guid.NewGuid();
            consent.GrantedAt = DateTime.UtcNow;

            db.DataConsents.Add(consent);

            await db.SaveChangesAsync();

            // Anchor the DataSharingConsent commitment in DKG (rx:consentCovers organization)
            var ual = await ConsentDkg.PublishAsync(consent, http, config);
            
            if (ual is not null)
            {
                consent.DkgUal = ual;
                await db.SaveChangesAsync();
            }

            return Results.Created($"/api/consents/{consent.Id}", consent);
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            AppDbContext db,
            IHttpClientFactory http,
            IConfiguration config) =>
        {
            // A consent of another patient is not found, as if it were not there.
            var own = UiAccessToken.PatientId(user);
            var consent = await db.DataConsents.FirstOrDefaultAsync(c => c.Id == id && c.PatientId == own);

            if (consent is null) {
                return Results.NotFound();
            }

            // Anchor a revocation tombstone in DKG (assets are immutable — cannot be
            // deleted). The physician-access gate then excludes this consent.
            await ConsentDkg.RevokeAsync(id, http, config);

            db.DataConsents.Remove(consent);

            await db.SaveChangesAsync();

            return Results.NoContent();
        });
    }
}
