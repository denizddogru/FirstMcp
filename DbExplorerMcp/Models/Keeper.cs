namespace DbExplorerMcp.Models;

/// <summary>
/// Bakim gorevlisi. Many-to-Many ↔ Animal (EF Core otomatik join table olusturur).
/// </summary>
public class Keeper
{
    public int Id { get; set; }
    public string FullName { get; set; } = null!;
    public string Specialization { get; set; } = null!;  // Mammals, Birds, Reptiles, General
    public DateOnly HireDate { get; set; }

    public List<Animal> Animals { get; set; } = [];
}
