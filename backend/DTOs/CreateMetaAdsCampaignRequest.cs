using System.ComponentModel.DataAnnotations;

namespace MandalAds.Api.DTOs;

/// <summary>Information required to create a Meta Ads campaign.</summary>
public sealed record CreateMetaAdsCampaignRequest
{
    [Required]
    public required string AccountId { get; init; }

    [Required, StringLength(255, MinimumLength = 1)]
    public required string Name { get; init; }

    [Required]
    public required string Objective { get; init; }

    [Required]
    public string Status { get; init; } = "PAUSED";

    [Required]
    public required IReadOnlyList<string> SpecialAdCategories { get; init; }
}
