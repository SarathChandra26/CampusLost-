using System.ComponentModel.DataAnnotations;

namespace CampusLost.Models;

/// <summary>
/// Represents a physical campus building or area where an item was lost or found.
/// </summary>
public class Location
{
    public int Id { get; set; }

    [Required]
    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? BuildingCode { get; set; }

    public ICollection<Item> Items { get; set; } = new List<Item>();
}
