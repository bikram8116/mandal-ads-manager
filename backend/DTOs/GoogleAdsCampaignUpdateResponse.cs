namespace MandalAds.Api.DTOs;

/// <summary>Confirmation that a Google Ads campaign update was accepted.</summary>
public sealed record GoogleAdsCampaignUpdateResponse(
    string CampaignId,
    string Message);
