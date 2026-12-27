namespace MandalAds.Api.DTOs;

/// <summary>Ad set settings and ads returned with a Meta campaign.</summary>
public sealed record MetaAdsAdSetResponse(
    string Id,
    string? Name,
    string? Status,
    long? DailyBudget,
    long? LifetimeBudget,
    string? BillingEvent,
    string? OptimizationGoal,
    string? BidStrategy,
    long? BidAmount,
    string? StartTime,
    string? EndTime,
    MetaAdsTargetingResponse? Targeting,
    IReadOnlyList<MetaAdsAdResponse>? Ads);
