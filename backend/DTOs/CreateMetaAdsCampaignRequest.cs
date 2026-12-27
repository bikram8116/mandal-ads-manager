using System.ComponentModel.DataAnnotations;
using System.Text.Json;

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

    public IReadOnlyList<string>? SpecialAdCategoryCountry { get; init; }

    public string? BuyingType { get; init; } = "AUCTION";

    public string? BidStrategy { get; init; }

    public long? SpendCap { get; init; }

    public bool IsAdsetBudgetSharingEnabled { get; init; }

    public bool? IsSkadnetworkAttribution { get; init; }

    public JsonElement? PromotedObject { get; init; }

    [Required]
    public required CreateMetaAdsAdSetRequest AdSet { get; init; }

    [Required]
    public required CreateMetaAdsCreativeRequest Creative { get; init; }
}
