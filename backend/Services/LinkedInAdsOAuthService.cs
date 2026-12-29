using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MandalAds.Api.Data;
using MandalAds.Api.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace MandalAds.Api.Services;

public sealed class LinkedInAdsOAuthService : ILinkedInAdsOAuthService
{
    private const int ConnectionId = 1;
    private readonly HttpClient _httpClient;
    private readonly AdsDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _tokenProtector;

    public LinkedInAdsOAuthService(
        HttpClient httpClient,
        AdsDbContext db,
        IConfiguration configuration,
        IDataProtectionProvider dataProtectionProvider)
    {
        _httpClient = httpClient;
        _db = db;
        _configuration = configuration;
        _tokenProtector = dataProtectionProvider.CreateProtector(
            "MandalAds.LinkedInAds.AccessToken.v1");
    }

    public async Task ExchangeCodeAndStoreAccessTokenAsync(
        string code,
        CancellationToken cancellationToken)
    {
        var clientId = _configuration["LinkedInAds:ClientId"];
        var clientSecret = _configuration["LinkedInAds:ClientSecret"];
        var redirectUri = _configuration["LinkedInAds:RedirectUri"];

        if (string.IsNullOrWhiteSpace(clientId) ||
            string.IsNullOrWhiteSpace(clientSecret) ||
            !Uri.TryCreate(redirectUri, UriKind.Absolute, out var callbackUri) ||
            (callbackUri.Scheme != Uri.UriSchemeHttp &&
             callbackUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new LinkedInAdsOAuthException(
                "Set LinkedInAds:ClientId, LinkedInAds:ClientSecret, and a valid HTTP or HTTPS LinkedInAds:RedirectUri.",
                StatusCodes.Status503ServiceUnavailable);
        }

        using var requestContent = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["redirect_uri"] = callbackUri.AbsoluteUri
            });

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(
                "https://www.linkedin.com/oauth/v2/accessToken",
                requestContent,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new LinkedInAdsOAuthException(
                "Could not reach LinkedIn's OAuth token service.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new LinkedInAdsOAuthException(
                    "LinkedIn rejected the authorization code. Start the connection flow again.",
                    StatusCodes.Status502BadGateway);
            }

            LinkedInOAuthTokenResponse? tokenResponse;
            try
            {
                tokenResponse = await response.Content
                    .ReadFromJsonAsync<LinkedInOAuthTokenResponse>(
                        cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new LinkedInAdsOAuthException(
                    "LinkedIn returned an invalid OAuth token response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            if (string.IsNullOrWhiteSpace(tokenResponse?.AccessToken) ||
                tokenResponse.ExpiresIn is not > 0)
            {
                throw new LinkedInAdsOAuthException(
                    "LinkedIn's OAuth token response did not contain a valid access token and expiration time.",
                    StatusCodes.Status502BadGateway);
            }

            var connection = await _db.LinkedInAdsConnections
                .SingleOrDefaultAsync(
                    item => item.Id == ConnectionId,
                    cancellationToken);

            connection ??= new LinkedInAdsConnection
            {
                Id = ConnectionId,
                EncryptedAccessToken = string.Empty
            };
            connection.EncryptedAccessToken =
                _tokenProtector.Protect(tokenResponse.AccessToken);
            connection.ExpiresAtUtc =
                DateTimeOffset.UtcNow.AddSeconds(tokenResponse.ExpiresIn.Value);
            connection.UpdatedAtUtc = DateTimeOffset.UtcNow;

            if (_db.Entry(connection).State == EntityState.Detached)
            {
                _db.LinkedInAdsConnections.Add(connection);
            }

            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed record LinkedInOAuthTokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] long? ExpiresIn);
}
