using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MandalAds.Api.Data;
using MandalAds.Api.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace MandalAds.Api.Services;

public sealed class GoogleAdsOAuthService : IGoogleAdsOAuthService
{
    private const int ConnectionId = 1;
    private readonly HttpClient _httpClient;
    private readonly AdsDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _tokenProtector;

    public GoogleAdsOAuthService(
        HttpClient httpClient,
        AdsDbContext db,
        IConfiguration configuration,
        IDataProtectionProvider dataProtectionProvider)
    {
        _httpClient = httpClient;
        _db = db;
        _configuration = configuration;
        _tokenProtector = dataProtectionProvider.CreateProtector(
            "MandalAds.GoogleAds.RefreshToken.v1");
    }

    public async Task ExchangeCodeAndStoreRefreshTokenAsync(
        string code,
        CancellationToken cancellationToken)
    {
        var clientId = _configuration["GoogleAds:ClientId"];
        var clientSecret = _configuration["GoogleAds:ClientSecret"];
        var redirectUri = _configuration["GoogleAds:RedirectUri"];

        if (string.IsNullOrWhiteSpace(clientId) ||
            string.IsNullOrWhiteSpace(clientSecret) ||
            !Uri.TryCreate(redirectUri, UriKind.Absolute, out var callbackUri) ||
            (callbackUri.Scheme != Uri.UriSchemeHttp &&
             callbackUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new GoogleAdsOAuthException(
                "Set GoogleAds:ClientId, GoogleAds:ClientSecret, and a valid HTTP or HTTPS GoogleAds:RedirectUri.",
                StatusCodes.Status503ServiceUnavailable);
        }

        using var requestContent = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["redirect_uri"] = callbackUri.AbsoluteUri,
                ["grant_type"] = "authorization_code"
            });

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(
                "https://oauth2.googleapis.com/token",
                requestContent,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new GoogleAdsOAuthException(
                "Could not reach Google's OAuth token service.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new GoogleAdsOAuthException(
                    "Google rejected the authorization code. Start the connection flow again.",
                    StatusCodes.Status502BadGateway);
            }

            GoogleOAuthTokenResponse? tokenResponse;
            try
            {
                tokenResponse = await response.Content
                    .ReadFromJsonAsync<GoogleOAuthTokenResponse>(
                        cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new GoogleAdsOAuthException(
                    "Google returned an invalid OAuth token response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            if (string.IsNullOrWhiteSpace(tokenResponse?.AccessToken))
            {
                throw new GoogleAdsOAuthException(
                    "Google's OAuth token response did not contain an access token.",
                    StatusCodes.Status502BadGateway);
            }

            var connection = await _db.GoogleAdsConnections
                .SingleOrDefaultAsync(
                    item => item.Id == ConnectionId,
                    cancellationToken);

            if (!string.IsNullOrWhiteSpace(tokenResponse.RefreshToken))
            {
                connection ??= new GoogleAdsConnection
                {
                    Id = ConnectionId,
                    EncryptedRefreshToken = string.Empty
                };
                connection.EncryptedRefreshToken =
                    _tokenProtector.Protect(tokenResponse.RefreshToken);
                connection.UpdatedAtUtc = DateTimeOffset.UtcNow;

                if (_db.Entry(connection).State == EntityState.Detached)
                {
                    _db.GoogleAdsConnections.Add(connection);
                }
            }
            else if (connection is null)
            {
                throw new GoogleAdsOAuthException(
                    "Google did not issue a refresh token. Revoke the existing Google account grant and connect again.",
                    StatusCodes.Status502BadGateway);
            }
            else
            {
                connection.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed record GoogleOAuthTokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken);
}
