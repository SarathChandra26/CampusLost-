using System.ComponentModel.DataAnnotations;

namespace CampusLost.Models;

/// <summary>
/// Represents an item category such as Electronics, ID Cards, or Backpacks.
/// </summary>
public class Category
{
    public int Id { get; set; }

    [Required]
    [MaxLength(60)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Description { get; set; }

    public ICollection<Item> Items { get; set; } = new List<Item>();
}
