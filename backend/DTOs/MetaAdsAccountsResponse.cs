namespace MandalAds.Api.DTOs;

/// <summary>Meta Ads accounts accessible to the connected user.</summary>
public sealed record MetaAdsAccountsResponse(
    IReadOnlyList<MetaAdsAccountResponse> Accounts);
