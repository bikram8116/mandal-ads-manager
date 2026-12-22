namespace MandalAds.Api.DTOs;

/// <summary>Google Ads customer IDs accessible to the connected account.</summary>
public sealed record GoogleAdsAccountsResponse(
    IReadOnlyList<string> Accounts);
