using EHealth.PatientApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Data;

public static class Seeder
{
    private static readonly Guid Pat1 = Guid.Parse("00000000-0000-0000-0000-000000000001");

    // Returns true if the database was seeded (false if it was already populated).
    public static bool Seed(AppDbContext db)
    {
        if (db.Patients.Any()) return false;

        db.Patients.Add(new Patient
        {
            Id = Pat1,
            FirstName = "Emily",
            LastName = "Carter",
            DateOfBirth = new DateOnly(1985, 3, 15),
            Gender = Gender.Female,
            Email = "emily.carter@example.com"
        });

        // Minimal seed: only the patient. Allergies, consents and lab results are
        // added live during the demo (each anchored in DKG at that point), so the
        // full data → DKG → ZKP flow is shown rather than pre-seeded.

        db.SaveChanges();
        return true;
    }

    public const string PasswordConfigKey = "SeedPatientPassword";

    // Sign-in credentials of the seeded patient: login e.carter, the demo password SeedPatientPassword (default
    // "demo"). Patients who register get theirs at POST /auth/register.
    public static void SeedCredentials(AppDbContext db, IConfiguration config)
    {
        CreateCredentialTable(db);
        if (db.PatientCredentials.Any(c => c.PatientId == Pat1) || !db.Patients.Any(p => p.Id == Pat1)) return;

        var credential = new PatientCredential { PatientId = Pat1, Login = "e.carter" };
        credential.PasswordHash = new PasswordHasher<PatientCredential>()
            .HashPassword(credential, config[PasswordConfigKey] ?? "demo");
        db.PatientCredentials.Add(credential);
        db.SaveChanges();
    }

    // EnsureCreated makes the columns only in a new database file; in a file made before consents named their
    // custodian, the column is added here, as EnsureCreated makes it (see DataConsent).
    public static void AddConsentCustodianColumn(AppDbContext db)
    {
        var connection = db.Database.GetDbConnection();
        db.Database.OpenConnection();
        try
        {
            using var columns = connection.CreateCommand();
            columns.CommandText = "SELECT COUNT(*) FROM pragma_table_info('DataConsents') WHERE name = 'CustodianId'";
            if (Convert.ToInt64(columns.ExecuteScalar()) == 0)
                db.Database.ExecuteSqlRaw("ALTER TABLE \"DataConsents\" ADD COLUMN \"CustodianId\" TEXT NULL");
        }
        finally
        {
            db.Database.CloseConnection();
        }
    }

    // EnsureCreated makes the tables only in a new database file; in a file made before the credentials
    // came, their table is made here, as EnsureCreated makes it (see AppDbContext).
    private static void CreateCredentialTable(AppDbContext db) => db.Database.ExecuteSqlRaw("""
        CREATE TABLE IF NOT EXISTS "PatientCredentials" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_PatientCredentials" PRIMARY KEY,
            "PatientId" TEXT NOT NULL,
            "Login" TEXT NOT NULL,
            "PasswordHash" TEXT NOT NULL,
            CONSTRAINT "FK_PatientCredentials_Patients_PatientId" FOREIGN KEY ("PatientId") REFERENCES "Patients" ("Id") ON DELETE CASCADE
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_PatientCredentials_Login" ON "PatientCredentials" ("Login");
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_PatientCredentials_PatientId" ON "PatientCredentials" ("PatientId");
        """);
}
