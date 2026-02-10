namespace DbExplorerMcp.Models;

public enum BiomeType
{
    Savanna,
    Tropical,
    Arctic,
    Desert,
    Forest,
    Aquatic
}

/// <summary>
/// Hayvan barınağı. Zoo → One-to-Many → Enclosure → One-to-Many → Animal
/// </summary>
public class Enclosure
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public BiomeType Biome { get; set; }
    public double AreaSquareMeters { get; set; }

    public int ZooId { get; set; }
    public Zoo Zoo { get; set; } = null!;

    public List<Animal> Animals { get; set; } = [];
}
