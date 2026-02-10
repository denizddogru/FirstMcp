using DbExplorerMcp.Models;
using Microsoft.EntityFrameworkCore;

namespace DbExplorerMcp.Data;

public class ZooDbContext : DbContext
{
    public ZooDbContext(DbContextOptions<ZooDbContext> options) : base(options) { }

    public DbSet<Zoo> Zoos => Set<Zoo>();
    public DbSet<Animal> Animals => Set<Animal>();
    public DbSet<Mammal> Mammals => Set<Mammal>();
    public DbSet<Bird> Birds => Set<Bird>();
    public DbSet<Reptile> Reptiles => Set<Reptile>();
    public DbSet<Enclosure> Enclosures => Set<Enclosure>();
    public DbSet<Keeper> Keepers => Set<Keeper>();
    public DbSet<MedicalRecord> MedicalRecords => Set<MedicalRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ── TPH Inheritance: Animal tablosunda Discriminator kolonu ──
        modelBuilder.Entity<Animal>()
            .HasDiscriminator<string>("AnimalType")
            .HasValue<Mammal>("Mammal")
            .HasValue<Bird>("Bird")
            .HasValue<Reptile>("Reptile");

        // ── One-to-One: Animal ↔ MedicalRecord ──
        modelBuilder.Entity<MedicalRecord>()
            .HasIndex(m => m.AnimalId)
            .IsUnique();

        modelBuilder.Entity<MedicalRecord>()
            .HasOne(m => m.Animal)
            .WithOne(a => a.MedicalRecord)
            .HasForeignKey<MedicalRecord>(m => m.AnimalId);

        // ── Many-to-Many: Animal ↔ Keeper (EF Core convention join table) ──
        modelBuilder.Entity<Animal>()
            .HasMany(a => a.Keepers)
            .WithMany(k => k.Animals);

        // ── Enum stored as string ──
        modelBuilder.Entity<Enclosure>()
            .Property(e => e.Biome)
            .HasConversion<string>();
    }
}
