namespace MandalAds.Api.DTOs;

/// <summary>Campaign details returned by the Meta Ads API.</summary>
public sealed record MetaAdsCampaignResponse(
    string Id,
    string? Name,
    string? Objective,
    string? Status,
    string? EffectiveStatus,
    string? CreatedTime);
