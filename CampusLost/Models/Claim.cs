using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampusLost.Models;

/// <summary>
/// Represents an ownership claim submitted by a student for a reported item.
/// PrivateVerificationDetail is intentionally hidden from public endpoints.
/// </summary>
public class Claim
{
    public int Id { get; set; }

    [Required]
    public int ItemId { get; set; }

    [Required]
    public string ClaimantUserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string OwnershipDescription { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string PrivateVerificationDetail { get; set; } = string.Empty;

    /// <summary>
    /// Allowed values: "Pending", "Approved", or "Rejected".
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "Pending";

    [MaxLength(500)]
    public string? AdminRemark { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(ItemId))]
    public Item? Item { get; set; }

    [ForeignKey(nameof(ClaimantUserId))]
    public ApplicationUser? ClaimantUser { get; set; }
}
