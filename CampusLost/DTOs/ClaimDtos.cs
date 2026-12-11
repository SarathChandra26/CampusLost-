using System.ComponentModel.DataAnnotations;

namespace CampusLost.DTOs;

public class CreateClaimRequestDto
{
    [Required]
    public int ItemId { get; set; }

    [Required]
    [MinLength(10)]
    [MaxLength(1000)]
    public string OwnershipDescription { get; set; } = string.Empty;

    [Required]
    [MinLength(4)]
    [MaxLength(500)]
    public string PrivateVerificationDetail { get; set; } = string.Empty;
}

public class MyClaimDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public string ItemStatus { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public string? ImagePath { get; set; }
    public string OwnershipDescription { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? AdminRemark { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AdminClaimDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public string ItemDescription { get; set; } = string.Empty;
    public string ItemStatus { get; set; } = string.Empty;
    public string? ItemImagePath { get; set; }
    public string ClaimantUserId { get; set; } = string.Empty;
    public string ClaimantName { get; set; } = string.Empty;
    public string ClaimantEmail { get; set; } = string.Empty;
    public string? ClaimantStudentId { get; set; }
    public string OwnershipDescription { get; set; } = string.Empty;
    public string PrivateVerificationDetail { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? AdminRemark { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ReviewClaimRequestDto
{
    [Required]
    [RegularExpression("^(Approved|Rejected)$", ErrorMessage = "Decision must be 'Approved' or 'Rejected'.")]
    public string Decision { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? AdminRemark { get; set; }
}
