namespace MandalAds.Api.DTOs;

/// <summary>Campaigns belonging to a Meta Ads account.</summary>
public sealed record MetaAdsCampaignsResponse(
    IReadOnlyList<MetaAdsCampaignResponse> Campaigns);
