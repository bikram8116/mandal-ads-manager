using MandalAds.Api.DTOs;

namespace MandalAds.Api.Services;

public interface IMetaAdsApiService
{
    Task<IReadOnlyList<MetaAdsAccountResponse>> ListAccountsAsync(
        CancellationToken cancellationToken);
}
