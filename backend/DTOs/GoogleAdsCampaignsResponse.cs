namespace MandalAds.Api.DTOs;

/// <summary>Campaigns belonging to a Google Ads customer.</summary>
public sealed record GoogleAdsCampaignsResponse(
    IReadOnlyList<GoogleAdsCampaignResponse> Campaigns);
