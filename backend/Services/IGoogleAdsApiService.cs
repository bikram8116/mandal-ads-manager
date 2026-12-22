using MandalAds.Api.DTOs;

namespace MandalAds.Api.Services;

public interface IGoogleAdsApiService
{
    Task<IReadOnlyList<string>> ListAccessibleCustomerResourceNamesAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GoogleAdsCampaignResponse>> ListCampaignsAsync(
        string customerId,
        CancellationToken cancellationToken);

    Task UpdateCampaignAsync(
        string campaignId,
        UpdateGoogleAdsCampaignRequest request,
        CancellationToken cancellationToken);
}
