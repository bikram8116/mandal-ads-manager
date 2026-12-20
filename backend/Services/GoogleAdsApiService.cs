using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MandalAds.Api.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace MandalAds.Api.Services;

public sealed class GoogleAdsApiService : IGoogleAdsApiService
{
    private const int ConnectionId = 1;
    private const string GoogleAdsApiEndpoint =
        "https://googleads.googleapis.com/v26/customers:listAccessibleCustomers";
    private readonly HttpClient _httpClient;
    private readonly AdsDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _tokenProtector;

    public GoogleAdsApiService(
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

    public async Task<IReadOnlyList<string>> ListAccessibleCustomerResourceNamesAsync(
        CancellationToken cancellationToken)
    {
        var clientId = _configuration["GoogleAds:ClientId"];
        var clientSecret = _configuration["GoogleAds:ClientSecret"];
        var developerToken = _configuration["GoogleAds:DeveloperToken"];

        if (string.IsNullOrWhiteSpace(clientId) ||
            string.IsNullOrWhiteSpace(clientSecret) ||
            string.IsNullOrWhiteSpace(developerToken))
        {
            throw new GoogleAdsApiException(
                "Set GoogleAds:ClientId, GoogleAds:ClientSecret, and GoogleAds:DeveloperToken.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var connection = await _db.GoogleAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);
        if (connection is null)
        {
            throw new GoogleAdsApiException(
                "Connect a Google Ads account before requesting accessible customers.",
                StatusCodes.Status409Conflict);
        }

        string refreshToken;
        try
        {
            refreshToken = _tokenProtector.Unprotect(
                connection.EncryptedRefreshToken);
        }
        catch (CryptographicException exception)
        {
            throw new GoogleAdsApiException(
                "The stored Google Ads token cannot be decrypted. Restore the Data Protection keys or reconnect the account.",
                StatusCodes.Status500InternalServerError,
                exception);
        }

        var accessToken = await RefreshAccessTokenAsync(
            clientId,
            clientSecret,
            refreshToken,
            cancellationToken);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            GoogleAdsApiEndpoint);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("developer-token", developerToken);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(
                request,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new GoogleAdsApiException(
                "Could not reach the Google Ads API.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new GoogleAdsApiException(
                    $"Google Ads API rejected the request (HTTP {(int)response.StatusCode}). Check the developer token and account access.",
                    StatusCodes.Status502BadGateway);
            }

            AccessibleCustomersResponse? result;
            try
            {
                result = await response.Content
                    .ReadFromJsonAsync<AccessibleCustomersResponse>(
                        cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new GoogleAdsApiException(
                    "Google Ads API returned an invalid response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            if (result?.ResourceNames is null)
            {
                throw new GoogleAdsApiException(
                    "Google Ads API response did not contain accessible customers.",
                    StatusCodes.Status502BadGateway);
            }

            return result.ResourceNames;
        }
    }

    private async Task<string> RefreshAccessTokenAsync(
        string clientId,
        string clientSecret,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        using var requestContent = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["refresh_token"] = refreshToken,
                ["grant_type"] = "refresh_token"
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
            throw new GoogleAdsApiException(
                "Could not reach Google's OAuth token service.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new GoogleAdsApiException(
                    "Google rejected the stored refresh token. Reconnect the Google Ads account.",
                    StatusCodes.Status401Unauthorized);
            }

            RefreshedAccessToken? tokenResponse;
            try
            {
                tokenResponse = await response.Content
                    .ReadFromJsonAsync<RefreshedAccessToken>(
                        cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new GoogleAdsApiException(
                    "Google returned an invalid OAuth token response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            if (string.IsNullOrWhiteSpace(tokenResponse?.AccessToken))
            {
                throw new GoogleAdsApiException(
                    "Google's OAuth response did not contain an access token.",
                    StatusCodes.Status502BadGateway);
            }

            return tokenResponse.AccessToken;
        }
    }

    private sealed record RefreshedAccessToken(
        [property: JsonPropertyName("access_token")] string? AccessToken);

    private sealed record AccessibleCustomersResponse(
        [property: JsonPropertyName("resourceNames")]
        IReadOnlyList<string>? ResourceNames);
}
