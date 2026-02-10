using DbExplorerMcp.Models;
using Microsoft.EntityFrameworkCore;

namespace DbExplorerMcp.Data;

public static class ZooSeeder
{
    public static async Task SeedAsync(ZooDbContext db)
    {
        if (await db.Zoos.AnyAsync())
        {
            Console.Error.WriteLine("Veritabani zaten dolu — seed atlanıyor.");
            return;
        }

        // ── Zoo ──
        var zoo = new Zoo
        {
            Name = "Istanbul Vahsi Yasam Parki",
            City = "Istanbul",
            OpenedDate = new DateOnly(2020, 5, 15)
        };

        // ── Enclosures ──
        var savanna = new Enclosure { Name = "Savana Alani", Biome = BiomeType.Savanna, AreaSquareMeters = 5000, Zoo = zoo };
        var tropical = new Enclosure { Name = "Tropik Kus Evi", Biome = BiomeType.Tropical, AreaSquareMeters = 1200, Zoo = zoo };
        var desert = new Enclosure { Name = "Colcu Surungen Evi", Biome = BiomeType.Desert, AreaSquareMeters = 800, Zoo = zoo };
        var arctic = new Enclosure { Name = "Kutup Barinagi", Biome = BiomeType.Arctic, AreaSquareMeters = 3000, Zoo = zoo };
        var aquatic = new Enclosure { Name = "Akvaryum", Biome = BiomeType.Aquatic, AreaSquareMeters = 2000, Zoo = zoo };

        // ── Keepers ──
        var ali = new Keeper { FullName = "Ali Yilmaz", Specialization = "Mammals", HireDate = new DateOnly(2019, 3, 1) };
        var zeynep = new Keeper { FullName = "Zeynep Kara", Specialization = "Birds", HireDate = new DateOnly(2020, 7, 15) };
        var mehmet = new Keeper { FullName = "Mehmet Demir", Specialization = "Reptiles", HireDate = new DateOnly(2021, 1, 10) };
        var ayse = new Keeper { FullName = "Ayse Celik", Specialization = "General", HireDate = new DateOnly(2018, 11, 20) };

        // ── Mammals ──
        var aslan = new Mammal
        {
            Name = "Simba", Species = "Panthera leo", BirthDate = new DateOnly(2018, 6, 12),
            WeightKg = 190, FurType = "Short", IsNocturnal = false, Enclosure = savanna,
            Keepers = [ali, ayse]
        };
        var fil = new Mammal
        {
            Name = "Dumbo", Species = "Loxodonta africana", BirthDate = new DateOnly(2015, 2, 20),
            WeightKg = 5400, FurType = "None", IsNocturnal = false, Enclosure = savanna,
            Keepers = [ali]
        };
        var kutupAyisi = new Mammal
        {
            Name = "Buz", Species = "Ursus maritimus", BirthDate = new DateOnly(2019, 12, 5),
            WeightKg = 450, FurType = "Long", IsNocturnal = false, Enclosure = arctic,
            Keepers = [ali, ayse]
        };
        var yarasa = new Mammal
        {
            Name = "Gece", Species = "Pteropus vampyrus", BirthDate = new DateOnly(2021, 8, 3),
            WeightKg = 1.1, FurType = "Short", IsNocturnal = true, Enclosure = tropical,
            Keepers = [ayse]
        };

        // ── Birds ──
        var kartal = new Bird
        {
            Name = "Ruzgar", Species = "Aquila chrysaetos", BirthDate = new DateOnly(2020, 4, 18),
            WeightKg = 6.5, WingspanCm = 220, CanFly = true, Enclosure = tropical,
            Keepers = [zeynep]
        };
        var penguen = new Bird
        {
            Name = "Tux", Species = "Aptenodytes forsteri", BirthDate = new DateOnly(2019, 7, 22),
            WeightKg = 35, WingspanCm = 80, CanFly = false, Enclosure = arctic,
            Keepers = [zeynep, ayse]
        };
        var papagan = new Bird
        {
            Name = "Lora", Species = "Ara macao", BirthDate = new DateOnly(2022, 1, 10),
            WeightKg = 1.2, WingspanCm = 100, CanFly = true, Enclosure = tropical,
            Keepers = [zeynep]
        };

        // ── Reptiles ──
        var timsah = new Reptile
        {
            Name = "Croc", Species = "Crocodylus niloticus", BirthDate = new DateOnly(2016, 9, 30),
            WeightKg = 700, IsVenomous = false, ScaleType = "Keeled", Enclosure = aquatic,
            Keepers = [mehmet]
        };
        var kobra = new Reptile
        {
            Name = "Naga", Species = "Naja naja", BirthDate = new DateOnly(2021, 3, 14),
            WeightKg = 2.5, IsVenomous = true, ScaleType = "Smooth", Enclosure = desert,
            Keepers = [mehmet, ayse]
        };
        var iguana = new Reptile
        {
            Name = "Yesilcik", Species = "Iguana iguana", BirthDate = new DateOnly(2022, 5, 8),
            WeightKg = 4.0, IsVenomous = false, ScaleType = "Granular", Enclosure = desert,
            Keepers = [mehmet]
        };

        // ── Medical Records (One-to-One) ──
        aslan.MedicalRecord = new MedicalRecord { BloodType = "A+", LastCheckup = new DateTime(2025, 11, 10, 0, 0, 0, DateTimeKind.Utc), Notes = "Sag on pati hafif topallama" };
        fil.MedicalRecord = new MedicalRecord { BloodType = "B-", LastCheckup = new DateTime(2025, 12, 1, 0, 0, 0, DateTimeKind.Utc), Notes = null };
        kutupAyisi.MedicalRecord = new MedicalRecord { BloodType = "O+", LastCheckup = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc), Notes = "Kis uykusu oncesi kontrol tamam" };
        yarasa.MedicalRecord = new MedicalRecord { BloodType = "AB+", LastCheckup = new DateTime(2025, 9, 5, 0, 0, 0, DateTimeKind.Utc), Notes = null };
        kartal.MedicalRecord = new MedicalRecord { BloodType = "A-", LastCheckup = new DateTime(2025, 11, 25, 0, 0, 0, DateTimeKind.Utc), Notes = "Sol kanat tuyleri dokuluyor" };
        penguen.MedicalRecord = new MedicalRecord { BloodType = "O-", LastCheckup = new DateTime(2025, 12, 15, 0, 0, 0, DateTimeKind.Utc), Notes = "Kilo artisi normal" };
        papagan.MedicalRecord = new MedicalRecord { BloodType = "B+", LastCheckup = new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc), Notes = null };
        timsah.MedicalRecord = new MedicalRecord { BloodType = "A+", LastCheckup = new DateTime(2025, 8, 18, 0, 0, 0, DateTimeKind.Utc), Notes = "Dis degisimi gozlemlendi" };
        kobra.MedicalRecord = new MedicalRecord { BloodType = "AB-", LastCheckup = new DateTime(2025, 10, 30, 0, 0, 0, DateTimeKind.Utc), Notes = "Zehir bezleri saglikli" };
        iguana.MedicalRecord = new MedicalRecord { BloodType = "B-", LastCheckup = new DateTime(2026, 1, 20, 0, 0, 0, DateTimeKind.Utc), Notes = "Kabuk degisimi tamamlandi" };

        db.Zoos.Add(zoo);
        db.Animals.AddRange(aslan, fil, kutupAyisi, yarasa, kartal, penguen, papagan, timsah, kobra, iguana);

        await db.SaveChangesAsync();

        Console.Error.WriteLine("Seed tamamlandi:");
        Console.Error.WriteLine("  1 Zoo, 5 Enclosure, 4 Keeper, 10 Animal (4 Mammal + 3 Bird + 3 Reptile), 10 MedicalRecord");
    }
}
