namespace MandalAds.Api.DTOs;

/// <summary>Campaign performance metrics for a Meta Ads reporting period.</summary>
public sealed record MetaAdsCampaignInsightResponse(
    string CampaignId,
    string? CampaignName,
    long? Impressions,
    long? Reach,
    long? Clicks,
    decimal? Spend,
    decimal? CostPerClick,
    decimal? ClickThroughRate,
    decimal? Frequency,
    string? DateStart,
    string? DateStop);
