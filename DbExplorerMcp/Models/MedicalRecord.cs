namespace DbExplorerMcp.Models;

/// <summary>
/// One-to-One: Her hayvanin tek bir saglik kaydi.
/// </summary>
public class MedicalRecord
{
    public int Id { get; set; }
    public string BloodType { get; set; } = null!;
    public DateTime LastCheckup { get; set; }
    public string? Notes { get; set; }

    // One-to-One FK
    public int AnimalId { get; set; }
    public Animal Animal { get; set; } = null!;
}
