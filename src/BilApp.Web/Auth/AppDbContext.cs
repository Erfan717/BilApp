using BilApp.Web.Reports;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BilApp.Web.Auth;

/// <summary>Brukere og lagrede rapporter lagres i SQLite.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<SavedReport> Reports => Set<SavedReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<SavedReport>(e =>
        {
            e.ToTable("SavedReports");
            e.HasKey(r => r.Id);
            e.HasIndex(r => new { r.UserId, r.CreatedAt });
            e.HasOne<IdentityUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>
    /// Prototypen bruker EnsureCreated, som ikke legger til nye tabeller i en database som finnes fra før.
    /// Denne lager tabellene som er kommet til siden. Bytt til EF-migreringer før lansering.
    /// </summary>
    public void EnsureSchema()
    {
        Database.EnsureCreated();
        Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "SavedReports" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_SavedReports" PRIMARY KEY,
                "UserId" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "Regnr" TEXT NULL,
                "Score" REAL NOT NULL,
                "Verdict" TEXT NOT NULL,
                "AskingPrice" INTEGER NOT NULL,
                "MarketValue" INTEGER NOT NULL,
                "InputJson" TEXT NOT NULL,
                "ReportJson" TEXT NOT NULL,
                CONSTRAINT "FK_SavedReports_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS "IX_SavedReports_UserId_CreatedAt" ON "SavedReports" ("UserId", "CreatedAt");
            """);
    }
}
