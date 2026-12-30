namespace MandalAds.Api.DTOs;

public sealed record LinkedInAdsAccountsResponse(
    IReadOnlyList<LinkedInAdsAccountResponse> Accounts);

public sealed record LinkedInAdsAccountResponse(
    string Id,
    string Name,
    string Currency,
    string Status);

public sealed record LinkedInAdsCampaignGroupsResponse(
    IReadOnlyList<LinkedInAdsCampaignGroupResponse> CampaignGroups);

public sealed record LinkedInAdsCampaignGroupResponse(
    string Id,
    string Name,
    string Status);

public sealed record LinkedInAdsCampaignsResponse(
    IReadOnlyList<LinkedInAdsCampaignResponse> Campaigns);

public sealed record LinkedInAdsCampaignResponse(
    string Id,
    string Name,
    string Status,
    string ObjectiveType,
    string CostType,
    string CampaignGroupId,
    string BudgetAmount,
    string CurrencyCode);

public sealed record CreateLinkedInAdsCampaignRequest(
    string AccountId,
    string CampaignGroupId,
    string Name,
    string ObjectiveType,
    string CostType,
    decimal DailyBudget,
    string CurrencyCode,
    string Country,
    string Language,
    string LocationUrn,
    string AssociatedEntityUrn,
    string PoliticalIntent,
    string Format = "STANDARD_UPDATE",
    decimal UnitCost = 0,
    long? ScheduleStart = null,
    long? ScheduleEnd = null,
    bool AudienceExpansionEnabled = false,
    string CreativeSelection = "OPTIMIZED",
    bool OffsiteDeliveryEnabled = false,
    bool ConnectedTelevisionOnly = false,
    string OptimizationTargetType = "NONE",
    string PacingStrategy = "LIFETIME");

public sealed record UpdateLinkedInAdsCampaignRequest(
    string? Name,
    string? Status,
    decimal? DailyBudget,
    string? CurrencyCode);
