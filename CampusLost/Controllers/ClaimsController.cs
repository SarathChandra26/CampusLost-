using System.Security.Claims;
using CampusLost.Data;
using CampusLost.DTOs;
using CampusLost.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClaimModel = CampusLost.Models.Claim;

namespace CampusLost.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ClaimsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public ClaimsController(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// Allows an authenticated student to submit an ownership claim for a reported item.
    /// PrivateVerificationDetail is stored for Admin review and never exposed publicly.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<MyClaimDto>> SubmitClaim([FromBody] CreateClaimRequestDto request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var item = await _dbContext.Items
            .Include(i => i.Location)
            .FirstOrDefaultAsync(i => i.Id == request.ItemId);

        if (item == null)
        {
            return NotFound(new { message = "The referenced item report does not exist." });
        }

        if (item.Status == "Recovered")
        {
            return BadRequest(new { message = "This item has already been marked as recovered." });
        }

        if (item.UserId == userId)
        {
            return BadRequest(new { message = "You cannot submit an ownership claim on your own report." });
        }

        var alreadyPending = await _dbContext.Claims.AnyAsync(c =>
            c.ItemId == request.ItemId &&
            c.ClaimantUserId == userId &&
            c.Status == "Pending");

        if (alreadyPending)
        {
            return Conflict(new { message = "You already have a pending claim for this item." });
        }

        var claim = new ClaimModel
        {
            ItemId = request.ItemId,
            ClaimantUserId = userId,
            OwnershipDescription = request.OwnershipDescription.Trim(),
            PrivateVerificationDetail = request.PrivateVerificationDetail.Trim(),
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Claims.Add(claim);

        // Notify the item reporter that a student submitted a claim for admin verification
        _dbContext.Notifications.Add(new Notification
        {
            UserId = item.UserId,
            Message = $"A student submitted an ownership claim for \"{item.ItemName}\". An administrator will review it shortly.",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync();

        return CreatedAtAction(nameof(GetMyClaims), new { id = claim.Id }, new MyClaimDto
        {
            Id = claim.Id,
            ItemId = item.Id,
            ItemName = item.ItemName,
            ItemType = item.ItemType,
            ItemStatus = item.Status,
            LocationName = item.Location?.Name ?? string.Empty,
            ImagePath = item.ImagePath,
            OwnershipDescription = claim.OwnershipDescription,
            Status = claim.Status,
            AdminRemark = claim.AdminRemark,
            CreatedAt = claim.CreatedAt
        });
    }

    /// <summary>
    /// Returns all ownership claims submitted by the logged-in student.
    /// Does not expose private verification answers of other students.
    /// </summary>
    [HttpGet("my")]
    public async Task<ActionResult<List<MyClaimDto>>> GetMyClaims()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var claims = await _dbContext.Claims
            .AsNoTracking()
            .Include(c => c.Item)
            .ThenInclude(i => i!.Location)
            .Where(c => c.ClaimantUserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new MyClaimDto
            {
                Id = c.Id,
                ItemId = c.ItemId,
                ItemName = c.Item != null ? c.Item.ItemName : string.Empty,
                ItemType = c.Item != null ? c.Item.ItemType : string.Empty,
                ItemStatus = c.Item != null ? c.Item.Status : string.Empty,
                LocationName = c.Item != null && c.Item.Location != null ? c.Item.Location.Name : string.Empty,
                ImagePath = c.Item != null ? c.Item.ImagePath : null,
                OwnershipDescription = c.OwnershipDescription,
                Status = c.Status,
                AdminRemark = c.AdminRemark,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync();

        return Ok(claims);
    }
}
