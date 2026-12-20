namespace MandalAds.Api.Services;

public interface IGoogleAdsOAuthService
{
    Task ExchangeCodeAndStoreRefreshTokenAsync(
        string code,
        CancellationToken cancellationToken);
}
