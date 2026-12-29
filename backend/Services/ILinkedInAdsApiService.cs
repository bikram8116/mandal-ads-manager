using MandalAds.Api.DTOs;

namespace MandalAds.Api.Services;

public interface ILinkedInAdsApiService
{
    Task<IReadOnlyList<LinkedInAdsAccountResponse>> ListAccountsAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<LinkedInAdsCampaignGroupResponse>> ListCampaignGroupsAsync(
        string accountId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<LinkedInAdsCampaignResponse>> ListCampaignsAsync(
        string accountId,
        CancellationToken cancellationToken);

    Task<LinkedInAdsCampaignResponse> CreateCampaignAsync(
        CreateLinkedInAdsCampaignRequest request,
        CancellationToken cancellationToken);

    Task UpdateCampaignAsync(
        string accountId,
        string campaignId,
        UpdateLinkedInAdsCampaignRequest request,
        CancellationToken cancellationToken);

    Task DeleteCampaignAsync(
        string accountId,
        string campaignId,
        CancellationToken cancellationToken);

    Task DisconnectAsync(CancellationToken cancellationToken);
}
