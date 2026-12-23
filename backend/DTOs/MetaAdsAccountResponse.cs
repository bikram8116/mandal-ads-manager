namespace MandalAds.Api.DTOs;

/// <summary>Details for a Meta Ads account accessible to the connected user.</summary>
public sealed record MetaAdsAccountResponse(
    string Id,
    string? AccountId,
    string? Name,
    string? Currency,
    string? TimeZoneName,
    int? AccountStatus);
