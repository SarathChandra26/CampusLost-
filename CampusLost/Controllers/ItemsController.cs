using System.Security.Claims;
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
public class ItemsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ImageStorageService _imageStorageService;
    private readonly ItemMatchingService _matchingService;

    public ItemsController(
        ApplicationDbContext dbContext,
        ImageStorageService imageStorageService,
        ItemMatchingService matchingService)
    {
        _dbContext = dbContext;
        _imageStorageService = imageStorageService;
        _matchingService = matchingService;
    }

    /// <summary>
    /// Browse and search reported Lost & Found items using LINQ filters.
    /// Never exposes private user emails or claim details.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<ItemDto>>> GetItems(
        [FromQuery] string? search,
        [FromQuery] int? categoryId,
        [FromQuery] int? locationId,
        [FromQuery] string? itemType,
        [FromQuery] string? status)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var query = _dbContext.Items
            .AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.Location)
            .Include(i => i.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(i =>
                i.ItemName.ToLower().Contains(term) ||
                i.Description.ToLower().Contains(term));
        }

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            query = query.Where(i => i.CategoryId == categoryId.Value);
        }

        if (locationId.HasValue && locationId.Value > 0)
        {
            query = query.Where(i => i.LocationId == locationId.Value);
        }

        if (!string.IsNullOrWhiteSpace(itemType) &&
            (itemType.Equals("Lost", StringComparison.OrdinalIgnoreCase) ||
             itemType.Equals("Found", StringComparison.OrdinalIgnoreCase)))
        {
            var normalizedType = itemType.Equals("Lost", StringComparison.OrdinalIgnoreCase) ? "Lost" : "Found";
            query = query.Where(i => i.ItemType == normalizedType);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(i => i.Status == status);
        }

        var items = await ProjectToItemDtos(query.OrderByDescending(i => i.CreatedAt), currentUserId)
            .ToListAsync();

        return Ok(items);
    }

    /// <summary>
    /// Returns a single reported item's public details.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ItemDto>> GetItemById(int id)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var item = await ProjectToItemDtos(
                _dbContext.Items.AsNoTracking().Where(i => i.Id == id),
                currentUserId)
            .FirstOrDefaultAsync();

        if (item == null)
        {
            return NotFound(new { message = "Item report not found." });
        }

        return Ok(item);
    }

    /// <summary>
    /// Returns summary counts and recent items for the Student Dashboard.
    /// </summary>
    [Authorize]
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardSummaryDto>> GetDashboard()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var totalLost = await _dbContext.Items.CountAsync(i => i.ItemType == "Lost");
        var totalFound = await _dbContext.Items.CountAsync(i => i.ItemType == "Found");
        var totalRecovered = await _dbContext.Items.CountAsync(i => i.Status == "Recovered");
        var myActiveReports = await _dbContext.Items.CountAsync(i => i.UserId == userId && i.Status == "Active");
        var myClaimsCount = await _dbContext.Claims.CountAsync(c => c.ClaimantUserId == userId);
        var unreadNotifications = await _dbContext.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead);

        var recentItems = await ProjectToItemDtos(
                _dbContext.Items.AsNoTracking().OrderByDescending(i => i.CreatedAt).Take(6),
                userId)
            .ToListAsync();

        var myReports = await ProjectToItemDtos(
                _dbContext.Items.AsNoTracking().Where(i => i.UserId == userId).OrderByDescending(i => i.CreatedAt),
                userId)
            .ToListAsync();

        return Ok(new DashboardSummaryDto
        {
            TotalLostItems = totalLost,
            TotalFoundItems = totalFound,
            TotalRecoveredItems = totalRecovered,
            MyActiveReportsCount = myActiveReports,
            MySubmittedClaimsCount = myClaimsCount,
            UnreadNotificationsCount = unreadNotifications,
            RecentItems = recentItems,
            MyReports = myReports
        });
    }

    /// <summary>
    /// Returns all reports submitted by the currently logged-in user.
    /// </summary>
    [Authorize]
    [HttpGet("my-reports")]
    public async Task<ActionResult<List<ItemDto>>> GetMyReports()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var items = await ProjectToItemDtos(
                _dbContext.Items.AsNoTracking().Where(i => i.UserId == userId).OrderByDescending(i => i.CreatedAt),
                userId)
            .ToListAsync();

        return Ok(items);
    }

    /// <summary>
    /// Submits a new Lost or Found item report with optional photograph upload,
    /// runs rule-based matching, and generates in-app match notifications.
    /// </summary>
    [Authorize]
    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<CreateItemResponseDto>> CreateItem([FromForm] CreateItemRequestDto request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var categoryExists = await _dbContext.Categories.AnyAsync(c => c.Id == request.CategoryId);
        if (!categoryExists)
        {
            return BadRequest(new { message = "Selected category does not exist." });
        }

        var locationExists = await _dbContext.Locations.AnyAsync(l => l.Id == request.LocationId);
        if (!locationExists)
        {
            return BadRequest(new { message = "Selected campus location does not exist." });
        }

        if (request.IncidentDate.Date > DateTime.UtcNow.Date.AddDays(1))
        {
            return BadRequest(new { message = "Incident date cannot be in the future." });
        }

        var (imageOk, imagePath, imageError) = await _imageStorageService.SaveImageAsync(request.Image);
        if (!imageOk)
        {
            return BadRequest(new { message = imageError });
        }

        var now = DateTime.UtcNow;
        var item = new Item
        {
            UserId = userId,
            ItemName = request.ItemName.Trim(),
            Description = request.Description.Trim(),
            CategoryId = request.CategoryId,
            LocationId = request.LocationId,
            ItemType = request.ItemType,
            ImagePath = imagePath,
            IncidentDate = request.IncidentDate,
            ReportedDate = now,
            Status = "Active",
            CreatedAt = now
        };

        _dbContext.Items.Add(item);
        await _dbContext.SaveChangesAsync();

        // Reload navigation properties for clean response mapping
        var savedItem = await _dbContext.Items
            .AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.Location)
            .Include(i => i.User)
            .FirstAsync(i => i.Id == item.Id);

        // Run rule-based matching against active opposite-type items
        var matches = await _matchingService.FindMatchesAsync(savedItem);

        if (matches.Count > 0)
        {
            var topMatch = matches[0];
            _dbContext.Notifications.Add(new Notification
            {
                UserId = userId,
                Message = $"Match alert: We found {matches.Count} potential match(es) for your {savedItem.ItemType.ToLower()} report \"{savedItem.ItemName}\" (top match: \"{topMatch.ItemName}\" at {topMatch.MatchPercentage}%).",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });

            // Also notify reporters of matched items (avoid duplicate notification to the same user)
            var matchedIds = matches.Select(m => m.ItemId).ToList();
            var matchedOwners = await _dbContext.Items
                .AsNoTracking()
                .Where(i => matchedIds.Contains(i.Id) && i.UserId != userId)
                .Select(i => new { i.Id, i.UserId, i.ItemName })
                .ToListAsync();

            foreach (var ownerItem in matchedOwners)
            {
                var score = matches.First(m => m.ItemId == ownerItem.Id).MatchPercentage;
                _dbContext.Notifications.Add(new Notification
                {
                    UserId = ownerItem.UserId,
                    Message = $"Potential match ({score}%): A new {savedItem.ItemType.ToLower()} report \"{savedItem.ItemName}\" may match your item \"{ownerItem.ItemName}\".",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _dbContext.SaveChangesAsync();
        }

        return CreatedAtAction(nameof(GetItemById), new { id = savedItem.Id }, new CreateItemResponseDto
        {
            Item = MapToItemDto(savedItem, userId),
            PotentialMatches = matches
        });
    }

    /// <summary>
    /// Computes potential opposite-type matches for an existing item report.
    /// </summary>
    [Authorize]
    [HttpGet("{id:int}/matches")]
    public async Task<ActionResult<List<MatchSuggestionDto>>> GetPotentialMatches(int id)
    {
        var item = await _dbContext.Items
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id);

        if (item == null)
        {
            return NotFound(new { message = "Item report not found." });
        }

        var matches = await _matchingService.FindMatchesAsync(item);
        return Ok(matches);
    }

    /// <summary>
    /// Deletes an item report. Allowed only for the item's owner or an Admin.
    /// </summary>
    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteItem(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = User.IsInRole("Admin");

        var item = await _dbContext.Items.FirstOrDefaultAsync(i => i.Id == id);
        if (item == null)
        {
            return NotFound(new { message = "Item report not found." });
        }

        if (item.UserId != userId && !isAdmin)
        {
            return Forbid();
        }

        _imageStorageService.DeleteUploadedImage(item.ImagePath);
        _dbContext.Items.Remove(item);
        await _dbContext.SaveChangesAsync();

        return Ok(new { message = "Item report deleted successfully." });
    }

    private static IQueryable<ItemDto> ProjectToItemDtos(IQueryable<Item> query, string? currentUserId)
    {
        return query.Select(i => new ItemDto
        {
            Id = i.Id,
            ItemName = i.ItemName,
            Description = i.Description,
            CategoryId = i.CategoryId,
            CategoryName = i.Category != null ? i.Category.Name : string.Empty,
            LocationId = i.LocationId,
            LocationName = i.Location != null ? i.Location.Name : string.Empty,
            ItemType = i.ItemType,
            ImagePath = i.ImagePath,
            ReportedDate = i.ReportedDate,
            IncidentDate = i.IncidentDate,
            Status = i.Status,
            CreatedAt = i.CreatedAt,
            ReportedByUserId = i.UserId,
            ReportedByName = i.User != null ? i.User.FullName : "Campus User",
            IsOwner = currentUserId != null && i.UserId == currentUserId
        });
    }

    private static ItemDto MapToItemDto(Item item, string? currentUserId) => new()
    {
        Id = item.Id,
        ItemName = item.ItemName,
        Description = item.Description,
        CategoryId = item.CategoryId,
        CategoryName = item.Category?.Name ?? string.Empty,
        LocationId = item.LocationId,
        LocationName = item.Location?.Name ?? string.Empty,
        ItemType = item.ItemType,
        ImagePath = item.ImagePath,
        ReportedDate = item.ReportedDate,
        IncidentDate = item.IncidentDate,
        Status = item.Status,
        CreatedAt = item.CreatedAt,
        ReportedByUserId = item.UserId,
        ReportedByName = item.User?.FullName ?? "Campus User",
        IsOwner = currentUserId != null && item.UserId == currentUserId
    };
}
