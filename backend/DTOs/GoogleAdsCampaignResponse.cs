namespace MandalAds.Api.DTOs;

/// <summary>Campaign details returned by Google Ads.</summary>
public sealed record GoogleAdsCampaignResponse(
    string Id,
    string Name,
    string Status,
    string AdvertisingChannelType,
    long BudgetMicros);
