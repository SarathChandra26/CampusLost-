using System.ComponentModel.DataAnnotations;

namespace CampusLost.DTOs;

public class CreateItemRequestDto
{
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
    /// Must be "Lost" or "Found".
    /// </summary>
    [Required]
    [RegularExpression("^(Lost|Found)$", ErrorMessage = "ItemType must be either 'Lost' or 'Found'.")]
    public string ItemType { get; set; } = string.Empty;

    [Required]
    public DateTime IncidentDate { get; set; }

    public IFormFile? Image { get; set; }
}

public class ItemDto
{
    public int Id { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int LocationId { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public string? ImagePath { get; set; }
    public DateTime ReportedDate { get; set; }
    public DateTime IncidentDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string ReportedByUserId { get; set; } = string.Empty;
    public string ReportedByName { get; set; } = string.Empty;
    public bool IsOwner { get; set; }
}

public class MatchSuggestionDto
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public DateTime IncidentDate { get; set; }
    public string? ImagePath { get; set; }
    public int MatchPercentage { get; set; }
    public List<string> MatchReasons { get; set; } = new();
}

public class CreateItemResponseDto
{
    public ItemDto Item { get; set; } = new();
    public List<MatchSuggestionDto> PotentialMatches { get; set; } = new();
}

public class DashboardSummaryDto
{
    public int TotalLostItems { get; set; }
    public int TotalFoundItems { get; set; }
    public int TotalRecoveredItems { get; set; }
    public int MyActiveReportsCount { get; set; }
    public int MySubmittedClaimsCount { get; set; }
    public int UnreadNotificationsCount { get; set; }
    public List<ItemDto> RecentItems { get; set; } = new();
    public List<ItemDto> MyReports { get; set; } = new();
}
