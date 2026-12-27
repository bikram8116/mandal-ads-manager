namespace MandalAds.Api.DTOs;

/// <summary>Campaign details returned by the Meta Ads API.</summary>
public sealed record MetaAdsCampaignResponse(
    string Id,
    string? Name,
    string? Objective,
    string? Status,
    string? EffectiveStatus,
    string? CreatedTime,
    string? BuyingType = null,
    string? BidStrategy = null,
    long? DailyBudget = null,
    long? LifetimeBudget = null,
    long? SpendCap = null,
    string? StartTime = null,
    string? StopTime = null,
    IReadOnlyList<string>? SpecialAdCategoryCountry = null,
    bool? IsAdSetBudgetSharingEnabled = null,
    IReadOnlyList<string>? SpecialAdCategories = null,
    IReadOnlyList<MetaAdsAdSetResponse>? AdSets = null);
