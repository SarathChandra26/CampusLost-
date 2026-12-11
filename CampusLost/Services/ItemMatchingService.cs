using System.Text.RegularExpressions;
using CampusLost.Data;
using CampusLost.DTOs;
using CampusLost.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusLost.Services;

/// <summary>
/// Rule-based matching engine that compares a newly reported Lost or Found item
/// against active opposite-type reports using category, location, keywords, and date proximity.
/// </summary>
public class ItemMatchingService
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "for", "with", "that", "this", "from", "have", "was", "were",
        "near", "around", "inside", "outside", "lost", "found", "item", "left", "has",
        "are", "been", "very", "some", "into", "onto", "about", "there", "their"
    };

    private readonly ApplicationDbContext _dbContext;

    public ItemMatchingService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// Finds up to 5 potential opposite-type matches scoring at least 35%.
    /// </summary>
    public async Task<List<MatchSuggestionDto>> FindMatchesAsync(Item sourceItem)
    {
        var oppositeType = sourceItem.ItemType == "Lost" ? "Found" : "Lost";

        // Query active opposite-type items (excluding items reported by the same user)
        var candidates = await _dbContext.Items
            .AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.Location)
            .Where(i => i.Id != sourceItem.Id
                        && i.ItemType == oppositeType
                        && i.Status == "Active")
            .ToListAsync();

        var sourceKeywords = ExtractKeywords($"{sourceItem.ItemName} {sourceItem.Description}");
        var results = new List<MatchSuggestionDto>();

        foreach (var candidate in candidates)
        {
            var (score, reasons) = CalculateMatchScore(sourceItem, sourceKeywords, candidate);

            // Only show meaningful matches (>= 35% confidence)
            if (score >= 35)
            {
                results.Add(new MatchSuggestionDto
                {
                    ItemId = candidate.Id,
                    ItemName = candidate.ItemName,
                    Description = candidate.Description,
                    ItemType = candidate.ItemType,
                    CategoryName = candidate.Category?.Name ?? string.Empty,
                    LocationName = candidate.Location?.Name ?? string.Empty,
                    IncidentDate = candidate.IncidentDate,
                    ImagePath = candidate.ImagePath,
                    MatchPercentage = score,
                    MatchReasons = reasons
                });
            }
        }

        return results
            .OrderByDescending(m => m.MatchPercentage)
            .ThenByDescending(m => m.IncidentDate)
            .Take(5)
            .ToList();
    }

    /// <summary>
    /// Calculates a 0-100 matching score using four simple, weighted rules:
    /// 1. Category match     = 35 points (same category)
    /// 2. Location match     = 25 points (same campus location)
    /// 3. Keyword overlap    = up to 25 points (shared words from item name & description)
    /// 4. Date proximity     = up to 15 points (within 1 day = 15, 3 days = 10, 7 days = 5)
    /// </summary>
    private static (int Score, List<string> Reasons) CalculateMatchScore(
        Item sourceItem,
        HashSet<string> sourceKeywords,
        Item candidate)
    {
        int score = 0;
        var reasons = new List<string>();

        // Rule 1: Exact category match (35%)
        if (sourceItem.CategoryId == candidate.CategoryId)
        {
            score += 35;
            reasons.Add("Same category");
        }

        // Rule 2: Exact campus location match (25%)
        if (sourceItem.LocationId == candidate.LocationId)
        {
            score += 25;
            reasons.Add("Same campus location");
        }

        // Rule 3: Keyword overlap in item name and description (up to 25%)
        var candidateKeywords = ExtractKeywords($"{candidate.ItemName} {candidate.Description}");
        if (sourceKeywords.Count > 0 && candidateKeywords.Count > 0)
        {
            var sharedKeywords = sourceKeywords.Intersect(candidateKeywords, StringComparer.OrdinalIgnoreCase).ToList();
            if (sharedKeywords.Count > 0)
            {
                int denominator = Math.Min(sourceKeywords.Count, candidateKeywords.Count);
                double ratio = (double)sharedKeywords.Count / denominator;
                int keywordPoints = (int)Math.Round(Math.Min(1.0, ratio) * 25);

                if (keywordPoints > 0)
                {
                    score += keywordPoints;
                    reasons.Add($"Matching keywords: {string.Join(", ", sharedKeywords.Take(4))}");
                }
            }
        }

        // Rule 4: Incident date proximity (up to 15%)
        double daysApart = Math.Abs((sourceItem.IncidentDate.Date - candidate.IncidentDate.Date).TotalDays);
        if (daysApart <= 1)
        {
            score += 15;
            reasons.Add("Reported within 1 day");
        }
        else if (daysApart <= 3)
        {
            score += 10;
            reasons.Add("Reported within 3 days");
        }
        else if (daysApart <= 7)
        {
            score += 5;
            reasons.Add("Reported within 7 days");
        }

        return (Math.Min(100, score), reasons);
    }

    private static HashSet<string> ExtractKeywords(string text)
    {
        var tokens = Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]{3,}")
            .Select(m => m.Value)
            .Where(word => !StopWords.Contains(word));

        return new HashSet<string>(tokens, StringComparer.OrdinalIgnoreCase);
    }
}
