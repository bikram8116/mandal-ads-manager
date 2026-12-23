using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MandalAds.Api.Data;
using MandalAds.Api.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace MandalAds.Api.Services;

public sealed class MetaAdsOAuthService : IMetaAdsOAuthService
{
    private const int ConnectionId = 1;
    private readonly HttpClient _httpClient;
    private readonly AdsDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _tokenProtector;

    public MetaAdsOAuthService(
        HttpClient httpClient,
        AdsDbContext db,
        IConfiguration configuration,
        IDataProtectionProvider dataProtectionProvider)
    {
        _httpClient = httpClient;
        _db = db;
        _configuration = configuration;
        _tokenProtector = dataProtectionProvider.CreateProtector(
            "MandalAds.MetaAds.AccessToken.v1");
    }

    public async Task ExchangeCodeAndStoreAccessTokenAsync(
        string code,
        CancellationToken cancellationToken)
    {
        var appId = _configuration["MetaAds:AppId"];
        var appSecret = _configuration["MetaAds:AppSecret"];
        var redirectUri = _configuration["MetaAds:RedirectUri"];
        var graphApiVersion = _configuration["MetaAds:GraphApiVersion"];

        if (string.IsNullOrWhiteSpace(appId) ||
            string.IsNullOrWhiteSpace(appSecret) ||
            !Uri.TryCreate(redirectUri, UriKind.Absolute, out var callbackUri) ||
            (callbackUri.Scheme != Uri.UriSchemeHttp &&
             callbackUri.Scheme != Uri.UriSchemeHttps) ||
            !IsValidGraphApiVersion(graphApiVersion))
        {
            throw new MetaAdsOAuthException(
                "Set MetaAds:AppId, MetaAds:AppSecret, a valid HTTP or HTTPS MetaAds:RedirectUri, and a valid MetaAds:GraphApiVersion.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var tokenEndpoint =
            $"https://graph.facebook.com/{graphApiVersion}/oauth/access_token";
        var shortLivedToken = await RequestTokenAsync(
            QueryHelpers.AddQueryString(
                tokenEndpoint,
                new Dictionary<string, string?>
                {
                    ["client_id"] = appId,
                    ["client_secret"] = appSecret,
                    ["redirect_uri"] = callbackUri.AbsoluteUri,
                    ["code"] = code
                }),
            cancellationToken);

        var longLivedToken = await RequestTokenAsync(
            QueryHelpers.AddQueryString(
                tokenEndpoint,
                new Dictionary<string, string?>
                {
                    ["grant_type"] = "fb_exchange_token",
                    ["client_id"] = appId,
                    ["client_secret"] = appSecret,
                    ["fb_exchange_token"] = shortLivedToken.AccessToken
                }),
            cancellationToken);

        if (longLivedToken.ExpiresIn is not > 0)
        {
            throw new MetaAdsOAuthException(
                "Meta's long-lived access token response did not contain a valid expiration time.",
                StatusCodes.Status502BadGateway);
        }

        var connection = await _db.MetaAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);

        connection ??= new MetaAdsConnection
        {
            Id = ConnectionId,
            EncryptedAccessToken = string.Empty
        };
        connection.EncryptedAccessToken =
            _tokenProtector.Protect(longLivedToken.AccessToken);
        connection.ExpiresAtUtc =
            DateTimeOffset.UtcNow.AddSeconds(longLivedToken.ExpiresIn.Value);
        connection.UpdatedAtUtc = DateTimeOffset.UtcNow;

        if (_db.Entry(connection).State == EntityState.Detached)
        {
            _db.MetaAdsConnections.Add(connection);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<ValidMetaOAuthTokenResponse> RequestTokenAsync(
        string requestUri,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.GetAsync(requestUri, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new MetaAdsOAuthException(
                "Could not reach Meta's OAuth token service.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new MetaAdsOAuthException(
                    "Meta rejected the authorization code or access token. Start the connection flow again.",
                    StatusCodes.Status502BadGateway);
            }

            MetaOAuthTokenResponse? tokenResponse;
            try
            {
                tokenResponse = await response.Content
                    .ReadFromJsonAsync<MetaOAuthTokenResponse>(
                        cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new MetaAdsOAuthException(
                    "Meta returned an invalid OAuth token response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            if (tokenResponse is null ||
                string.IsNullOrWhiteSpace(tokenResponse.AccessToken))
            {
                throw new MetaAdsOAuthException(
                    "Meta's OAuth token response did not contain an access token.",
                    StatusCodes.Status502BadGateway);
            }

            return new ValidMetaOAuthTokenResponse(
                tokenResponse.AccessToken,
                tokenResponse.ExpiresIn);
        }
    }

    private static bool IsValidGraphApiVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version) ||
            version[0] != 'v')
        {
            return false;
        }

        var parts = version[1..].Split('.');
        return parts.Length == 2 &&
               parts.All(part =>
                   part.Length > 0 &&
                   part.All(character => character is >= '0' and <= '9'));
    }

    private sealed record MetaOAuthTokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] long? ExpiresIn);

    private sealed record ValidMetaOAuthTokenResponse(
        string AccessToken,
        long? ExpiresIn);
}
