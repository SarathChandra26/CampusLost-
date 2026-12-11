using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampusLost.Models;

/// <summary>
/// Represents either a Lost or Found item report submitted by a campus user.
/// </summary>
public class Item
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string ItemName { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    public int CategoryId { get; set; }

    [Required]
    public int LocationId { get; set; }

    /// <summary>
    /// Allowed values: "Lost" or "Found".
    /// </summary>
    [Required]
    [MaxLength(10)]
    public string ItemType { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? ImagePath { get; set; }

    public DateTime ReportedDate { get; set; } = DateTime.UtcNow;

    public DateTime IncidentDate { get; set; }

    /// <summary>
    /// Allowed values: "Active", "Claimed", or "Recovered".
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(UserId))]
    public ApplicationUser? User { get; set; }

    [ForeignKey(nameof(CategoryId))]
    public Category? Category { get; set; }

    [ForeignKey(nameof(LocationId))]
    public Location? Location { get; set; }

    public ICollection<Claim> Claims { get; set; } = new List<Claim>();
}
