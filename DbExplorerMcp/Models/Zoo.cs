namespace DbExplorerMcp.Models;

/// <summary>
/// Hayvanat bahcesi. One-to-Many → Enclosure
/// </summary>
public class Zoo
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string City { get; set; } = null!;
    public DateOnly OpenedDate { get; set; }

    public List<Enclosure> Enclosures { get; set; } = [];
}
