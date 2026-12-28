using MandalAds.Api.DTOs;

namespace MandalAds.Api.Services;

public interface IMetaAdsApiService
{
    Task DisconnectAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<MetaAdsAccountResponse>> ListAccountsAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MetaAdsCampaignResponse>> ListCampaignsAsync(
        string accountId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MetaAdsCampaignInsightResponse>> GetCampaignInsightsAsync(
        string accountId,
        string datePreset,
        CancellationToken cancellationToken);

    Task<MetaAdsCampaignCreationResponse> CreateCampaignAsync(
        CreateMetaAdsCampaignRequest request,
        CancellationToken cancellationToken);

    Task<MetaAdsCampaignResponse> UpdateCampaignAsync(
        string campaignId,
        UpdateMetaAdsCampaignRequest request,
        CancellationToken cancellationToken);

    Task DeleteCampaignAsync(
        string campaignId,
        CancellationToken cancellationToken);
}
