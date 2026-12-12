using EHealth.PatientApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EHealth.PatientApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<AllergyRecord> AllergyRecords => Set<AllergyRecord>();
    public DbSet<DataConsent> DataConsents => Set<DataConsent>();
    public DbSet<PhrNote> PhrNotes => Set<PhrNote>();
    public DbSet<PhrDocument> PhrDocuments => Set<PhrDocument>();
    public DbSet<PatientCredential> PatientCredentials => Set<PatientCredential>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // One credential per patient, one patient per login; a patient removed takes the credential along.
        b.Entity<PatientCredential>(c =>
        {
            c.HasIndex(x => x.Login).IsUnique();
            c.HasIndex(x => x.PatientId).IsUnique();
            c.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
