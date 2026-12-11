using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace CampusLost.Models;

/// <summary>
/// Represents a campus user (Student or Admin) managed by ASP.NET Core Identity.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? StudentIdNumber { get; set; }

    [MaxLength(80)]
    public string? Department { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ICollection<Item> ReportedItems { get; set; } = new List<Item>();
    public ICollection<Claim> SubmittedClaims { get; set; } = new List<Claim>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
