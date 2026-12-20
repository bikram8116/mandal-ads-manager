namespace MandalAds.Api.Services;

public interface IGoogleAdsApiService
{
    Task<IReadOnlyList<string>> ListAccessibleCustomerResourceNamesAsync(
        CancellationToken cancellationToken);
}
