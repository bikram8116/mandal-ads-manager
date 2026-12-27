namespace MandalAds.Api.DTOs;

/// <summary>An ad and its associated creative returned by Meta.</summary>
public sealed record MetaAdsAdResponse(
    string Id,
    string? Name,
    string? Status,
    MetaAdsCreativeResponse? Creative);
