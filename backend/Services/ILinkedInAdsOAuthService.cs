namespace MandalAds.Api.Services;

public interface ILinkedInAdsOAuthService
{
    Task ExchangeCodeAndStoreAccessTokenAsync(
        string code,
        CancellationToken cancellationToken);
}
