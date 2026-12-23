namespace MandalAds.Api.Services;

public interface IMetaAdsOAuthService
{
    Task ExchangeCodeAndStoreAccessTokenAsync(
        string code,
        CancellationToken cancellationToken);
}
