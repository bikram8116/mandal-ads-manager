namespace MandalAds.Api.DTOs;

/// <summary>IDs of all Meta Ads objects created in a campaign setup.</summary>
public sealed record MetaAdsCampaignCreationResponse(
    string Id,
    string Name,
    string AdSetId,
    string CreativeId,
    string AdId,
    string Status);
