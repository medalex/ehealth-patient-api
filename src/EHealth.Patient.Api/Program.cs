using EHealth.PatientApi;
using EHealth.PatientApi.Data;
using EHealth.PatientApi.Endpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(opt =>
    // ConnectionStrings:Default points the database elsewhere, e.g. at a file seeded for the evaluation.
    opt.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=data.db"));

builder.Services.AddHttpClient();
builder.Services.AddSingleton(SourceKey.FromConfig(builder.Configuration));
builder.Services.AddMfssiaAccess();
builder.Services.AddUiAccess();
builder.Services.AddSingleton<AbsenceStatements>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "eHealth Patient Service", Version = "v1" });
    // The Authorize button: the bearer token sent with every request tried out.
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "/api: the accessToken of POST /auth/login or /auth/register. /records: an MFSSIA access token.",
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = [],
    });
});

builder.Services.AddCors(opt =>
    opt.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    Seeder.AddConsentCustodianColumn(db);

    // On a fresh seed, anchor seeded records in DKG so MFSSIA can resolve them via SPARQL:
    //   - consents  → physician-access gate (C-DOC-AUTHZ)
    //   - allergies → patient-record / contraindication proof (ZKP P2 NoContraindication)
    if (Seeder.Seed(db))
    {
        var http = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        foreach (var consent in db.DataConsents.ToList())
        {
            var ual = await EHealth.PatientApi.Dkg.ConsentDkg.PublishAsync(consent, http, config);
            if (ual is not null) consent.DkgUal = ual;
        }

        foreach (var allergy in db.AllergyRecords.ToList())
        {
            var ual = await EHealth.PatientApi.Dkg.AllergyDkg.PublishAsync(allergy, http, config);
            if (ual is not null) allergy.DkgUal = ual;
        }

        await db.SaveChangesAsync();
    }

    Seeder.SeedCredentials(db, app.Configuration);
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Patient API v1"));
AuthEndpoints.Map(app);
PatientEndpoints.Map(app);
AllergyEndpoints.Map(app);
ConsentEndpoints.Map(app);
NoteEndpoints.Map(app);
DocumentEndpoints.Map(app);
ExternalAccessEndpoints.Map(app);

// Liveness for the demo monitor: open, says only that the service answers.
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).WithTags("Health");

MfssiaRegistrationService.RegisterOnStart(app);

app.Run();

public partial class Program { }
