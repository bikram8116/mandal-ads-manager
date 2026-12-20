namespace MandalAds.Api.DTOs;

/// <summary>Google Ads customer resources accessible to the connected account.</summary>
public sealed record GoogleAdsAccessibleCustomersResponse(
    IReadOnlyList<string> ResourceNames);
