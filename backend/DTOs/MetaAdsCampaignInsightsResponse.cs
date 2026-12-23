namespace MandalAds.Api.DTOs;

/// <summary>Campaign performance metrics for a Meta Ads account.</summary>
public sealed record MetaAdsCampaignInsightsResponse(
    string DatePreset,
    IReadOnlyList<MetaAdsCampaignInsightResponse> Insights);
