namespace DbExplorerMcp.Models;

/// <summary>
/// Base class — TPH (Table Per Hierarchy) inheritance.
/// Mammal, Bird, Reptile bu siniftan turetilir.
/// </summary>
public abstract class Animal
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Species { get; set; } = null!;
    public DateOnly BirthDate { get; set; }
    public double WeightKg { get; set; }

    // One-to-Many: Enclosure → Animal
    public int EnclosureId { get; set; }
    public Enclosure Enclosure { get; set; } = null!;

    // One-to-One: Animal → MedicalRecord
    public MedicalRecord? MedicalRecord { get; set; }

    // Many-to-Many: Animal ↔ Keeper
    public List<Keeper> Keepers { get; set; } = [];
}

public class Mammal : Animal
{
    public string FurType { get; set; } = null!;     // Short, Long, None
    public bool IsNocturnal { get; set; }
}

public class Bird : Animal
{
    public double WingspanCm { get; set; }
    public bool CanFly { get; set; }
}

public class Reptile : Animal
{
    public bool IsVenomous { get; set; }
    public string ScaleType { get; set; } = null!;   // Smooth, Keeled, Granular
}
