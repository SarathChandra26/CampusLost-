using CampusLost.Data;
using CampusLost.DTOs;
using CampusLost.Models;
using CampusLost.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusLost.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ImageStorageService _imageStorageService;

    public AdminController(
        ApplicationDbContext dbContext,
        ImageStorageService imageStorageService)
    {
        _dbContext = dbContext;
        _imageStorageService = imageStorageService;
    }

    /// <summary>
    /// Returns high-level statistics for the Admin Dashboard.
    /// </summary>
    [HttpGet("overview")]
    public async Task<ActionResult<object>> GetOverview()
    {
        var totalItems = await _dbContext.Items.CountAsync();
        var activeLost = await _dbContext.Items.CountAsync(i => i.ItemType == "Lost" && i.Status == "Active");
        var activeFound = await _dbContext.Items.CountAsync(i => i.ItemType == "Found" && i.Status == "Active");
        var recoveredItems = await _dbContext.Items.CountAsync(i => i.Status == "Recovered");
        var pendingClaims = await _dbContext.Claims.CountAsync(c => c.Status == "Pending");
        var totalUsers = await _dbContext.Users.CountAsync();

        return Ok(new
        {
            totalItems,
            activeLost,
            activeFound,
            recoveredItems,
            pendingClaims,
            totalUsers
        });
    }

    /// <summary>
    /// Lists all reported items along with reporter metadata for administrative moderation.
    /// </summary>
    [HttpGet("items")]
    public async Task<ActionResult<List<object>>> GetAllItems()
    {
        var items = await _dbContext.Items
            .AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.Location)
            .Include(i => i.User)
            .Include(i => i.Claims)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new
            {
                id = i.Id,
                itemName = i.ItemName,
                description = i.Description,
                itemType = i.ItemType,
                status = i.Status,
                categoryName = i.Category != null ? i.Category.Name : string.Empty,
                locationName = i.Location != null ? i.Location.Name : string.Empty,
                imagePath = i.ImagePath,
                incidentDate = i.IncidentDate,
                createdAt = i.CreatedAt,
                reporterName = i.User != null ? i.User.FullName : "Unknown",
                reporterEmail = i.User != null ? i.User.Email : string.Empty,
                reporterStudentId = i.User != null ? i.User.StudentIdNumber : null,
                claimsCount = i.Claims.Count
            })
            .ToListAsync();

        return Ok(items);
    }

    /// <summary>
    /// Lists ownership claims for Admin review, including PrivateVerificationDetail.
    /// </summary>
    [HttpGet("claims")]
    public async Task<ActionResult<List<AdminClaimDto>>> GetClaims([FromQuery] string? status)
    {
        var query = _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Item)
            .Include(c => c.ClaimantUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(c => c.Status == status);
        }

        var claims = await query
            .OrderByDescending(c => c.Status == "Pending")
            .ThenByDescending(c => c.CreatedAt)
            .Select(c => new AdminClaimDto
            {
                Id = c.Id,
                ItemId = c.ItemId,
                ItemName = c.Item != null ? c.Item.ItemName : string.Empty,
                ItemType = c.Item != null ? c.Item.ItemType : string.Empty,
                ItemDescription = c.Item != null ? c.Item.Description : string.Empty,
                ItemStatus = c.Item != null ? c.Item.Status : string.Empty,
                ItemImagePath = c.Item != null ? c.Item.ImagePath : null,
                ClaimantUserId = c.ClaimantUserId,
                ClaimantName = c.ClaimantUser != null ? c.ClaimantUser.FullName : "Student",
                ClaimantEmail = c.ClaimantUser != null ? c.ClaimantUser.Email ?? string.Empty : string.Empty,
                ClaimantStudentId = c.ClaimantUser != null ? c.ClaimantUser.StudentIdNumber : null,
                OwnershipDescription = c.OwnershipDescription,
                PrivateVerificationDetail = c.PrivateVerificationDetail,
                Status = c.Status,
                AdminRemark = c.AdminRemark,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync();

        return Ok(claims);
    }

    /// <summary>
    /// Approves or rejects a student's ownership claim with an administrative remark.
    /// </summary>
    [HttpPut("claims/{id:int}/review")]
    public async Task<IActionResult> ReviewClaim(int id, [FromBody] ReviewClaimRequestDto request)
    {
        var claim = await _dbContext.Claims
            .Include(c => c.Item)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (claim == null)
        {
            return NotFound(new { message = "Claim not found." });
        }

        if (claim.Status != "Pending")
        {
            return BadRequest(new { message = $"This claim has already been {claim.Status.ToLower()}." });
        }

        claim.Status = request.Decision;
        claim.AdminRemark = string.IsNullOrWhiteSpace(request.AdminRemark) ? null : request.AdminRemark.Trim();

        var itemName = claim.Item?.ItemName ?? $"Item #{claim.ItemId}";
        var remarkSuffix = string.IsNullOrWhiteSpace(claim.AdminRemark) ? string.Empty : $" Remark: {claim.AdminRemark}";

        if (request.Decision == "Approved")
        {
            if (claim.Item != null && claim.Item.Status == "Active")
            {
                claim.Item.Status = "Claimed";
            }

            // Notify the approved claimant
            _dbContext.Notifications.Add(new Notification
            {
                UserId = claim.ClaimantUserId,
                Message = $"Claim approved: Your ownership claim for \"{itemName}\" was approved.{remarkSuffix}",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });

            // Notify the item reporter as well
            if (claim.Item != null && claim.Item.UserId != claim.ClaimantUserId)
            {
                _dbContext.Notifications.Add(new Notification
                {
                    UserId = claim.Item.UserId,
                    Message = $"Update on \"{itemName}\": An ownership claim was approved by administration and the item is now marked as Claimed.",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                });
            }

            // Automatically reject other competing pending claims for the same item
            var competingClaims = await _dbContext.Claims
                .Where(c => c.ItemId == claim.ItemId && c.Id != claim.Id && c.Status == "Pending")
                .ToListAsync();

            foreach (var otherClaim in competingClaims)
            {
                otherClaim.Status = "Rejected";
                otherClaim.AdminRemark = "Another ownership claim was verified and approved for this item.";
                _dbContext.Notifications.Add(new Notification
                {
                    UserId = otherClaim.ClaimantUserId,
                    Message = $"Claim update: Your claim for \"{itemName}\" was rejected because another claim was verified by administration.",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
        else
        {
            _dbContext.Notifications.Add(new Notification
            {
                UserId = claim.ClaimantUserId,
                Message = $"Claim rejected: Your ownership claim for \"{itemName}\" was not approved.{remarkSuffix}",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync();

        return Ok(new
        {
            message = $"Claim #{claim.Id} has been {claim.Status.ToLower()}.",
            claimId = claim.Id,
            status = claim.Status,
            itemStatus = claim.Item?.Status
        });
    }

    /// <summary>
    /// Marks a reported item as Recovered and notifies the reporter and approved claimant.
    /// </summary>
    [HttpPut("items/{id:int}/recover")]
    public async Task<IActionResult> MarkItemAsRecovered(int id)
    {
        var item = await _dbContext.Items
            .Include(i => i.Claims)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (item == null)
        {
            return NotFound(new { message = "Item report not found." });
        }

        if (item.Status == "Recovered")
        {
            return BadRequest(new { message = "Item is already marked as Recovered." });
        }

        item.Status = "Recovered";

        var notifiedUserIds = new HashSet<string> { item.UserId };
        _dbContext.Notifications.Add(new Notification
        {
            UserId = item.UserId,
            Message = $"Item recovered: \"{item.ItemName}\" has been marked as Recovered by campus administration.",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        var approvedClaimant = item.Claims.FirstOrDefault(c => c.Status == "Approved");
        if (approvedClaimant != null && notifiedUserIds.Add(approvedClaimant.ClaimantUserId))
        {
            _dbContext.Notifications.Add(new Notification
            {
                UserId = approvedClaimant.ClaimantUserId,
                Message = $"Item recovered: \"{item.ItemName}\" has been marked as Recovered. Thank you for using CampusLost!",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync();

        return Ok(new { message = $"Item \"{item.ItemName}\" marked as Recovered." });
    }

    /// <summary>
    /// Removes an inappropriate or duplicate item report.
    /// </summary>
    [HttpDelete("items/{id:int}")]
    public async Task<IActionResult> RemoveItem(int id)
    {
        var item = await _dbContext.Items.FirstOrDefaultAsync(i => i.Id == id);
        if (item == null)
        {
            return NotFound(new { message = "Item report not found." });
        }

        _imageStorageService.DeleteUploadedImage(item.ImagePath);
        _dbContext.Items.Remove(item);

        _dbContext.Notifications.Add(new Notification
        {
            UserId = item.UserId,
            Message = $"Moderation notice: Your report \"{item.ItemName}\" was removed by an administrator (duplicate or policy review).",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync();

        return Ok(new { message = "Item report removed successfully." });
    }
}
