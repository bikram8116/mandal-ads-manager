using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MandalAds.Api.Data;
using MandalAds.Api.DTOs;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace MandalAds.Api.Services;

public sealed class MetaAdsApiService : IMetaAdsApiService
{
    private const int ConnectionId = 1;
    private readonly HttpClient _httpClient;
    private readonly AdsDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _tokenProtector;

    public MetaAdsApiService(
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

    public async Task<IReadOnlyList<MetaAdsAccountResponse>> ListAccountsAsync(
        CancellationToken cancellationToken)
    {
        var connection = await _db.MetaAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);

        if (connection is null)
        {
            throw new MetaAdsApiException(
                "Connect a Meta Ads account before requesting ad accounts.",
                StatusCodes.Status409Conflict);
        }

        if (connection.ExpiresAtUtc is not null &&
            connection.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            throw new MetaAdsApiException(
                "The Meta access token has expired. Reconnect your Meta Ads account.",
                StatusCodes.Status401Unauthorized);
        }

        string accessToken;
        try
        {
            accessToken = _tokenProtector.Unprotect(
                connection.EncryptedAccessToken);
        }
        catch (CryptographicException exception)
        {
            throw new MetaAdsApiException(
                "The stored Meta access token could not be decrypted. Reconnect your Meta Ads account.",
                StatusCodes.Status500InternalServerError,
                exception);
        }

        var graphApiVersion = _configuration["MetaAds:GraphApiVersion"];
        if (!MetaAdsGraphApiVersion.IsValid(graphApiVersion))
        {
            throw new MetaAdsApiException(
                "Set MetaAds:GraphApiVersion to a valid version such as v27.0.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var endpoint =
            $"https://graph.facebook.com/{graphApiVersion}/me/adaccounts";
        var accounts = new List<MetaAdsAccountResponse>();
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;

        while (true)
        {
            var query = new Dictionary<string, string?>
            {
                ["fields"] = "id,account_id,name,currency,timezone_name,account_status",
                ["limit"] = "100"
            };
            if (cursor is not null)
            {
                query["after"] = cursor;
            }

            var page = await GetAccountPageAsync(
                QueryHelpers.AddQueryString(endpoint, query),
                accessToken,
                cancellationToken);

            foreach (var account in page.Data)
            {
                if (string.IsNullOrWhiteSpace(account.Id))
                {
                    throw new MetaAdsApiException(
                        "Meta returned an ad account without an ID.",
                        StatusCodes.Status502BadGateway);
                }

                accounts.Add(new MetaAdsAccountResponse(
                    account.Id,
                    account.AccountId,
                    account.Name,
                    account.Currency,
                    account.TimeZoneName,
                    account.AccountStatus));
            }

            cursor = page.Paging?.Cursors?.After;
            if (string.IsNullOrWhiteSpace(cursor))
            {
                break;
            }

            if (!seenCursors.Add(cursor))
            {
                throw new MetaAdsApiException(
                    "Meta returned a repeated ad account page cursor.",
                    StatusCodes.Status502BadGateway);
            }
        }

        return accounts;
    }

    private async Task<MetaAccountPage> GetAccountPageAsync(
        string requestUri,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(
                request,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new MetaAdsApiException(
                "Could not reach the Meta Graph API.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var error = await ReadGraphApiErrorAsync(
                    response,
                    cancellationToken);
                var statusCode = GetApiErrorStatusCode(
                    response.StatusCode,
                    error?.Code);

                throw new MetaAdsApiException(
                    error?.Message ?? "Meta rejected the ad accounts request.",
                    statusCode);
            }

            MetaAccountPage? page;
            try
            {
                page = await response.Content
                    .ReadFromJsonAsync<MetaAccountPage>(
                        cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new MetaAdsApiException(
                    "Meta returned an invalid ad accounts response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            var accounts = page?.Data;
            if (page is null || accounts is null)
            {
                throw new MetaAdsApiException(
                    "Meta's ad accounts response did not contain account data.",
                    StatusCodes.Status502BadGateway);
            }

            return new MetaAccountPage(accounts, page.Paging);
        }
    }

    private static async Task<MetaGraphApiError?> ReadGraphApiErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var errorResponse = await response.Content
                .ReadFromJsonAsync<MetaGraphApiErrorResponse>(
                    cancellationToken: cancellationToken);
            return errorResponse?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int GetApiErrorStatusCode(
        HttpStatusCode responseStatusCode,
        int? errorCode)
    {
        if (responseStatusCode == HttpStatusCode.Unauthorized ||
            errorCode == 190)
        {
            return StatusCodes.Status401Unauthorized;
        }

        if (responseStatusCode == HttpStatusCode.Forbidden ||
            errorCode is 10 or 200)
        {
            return StatusCodes.Status403Forbidden;
        }

        if (responseStatusCode == HttpStatusCode.TooManyRequests)
        {
            return StatusCodes.Status429TooManyRequests;
        }

        return StatusCodes.Status502BadGateway;
    }

    private sealed record MetaAccountPage(
        [property: JsonPropertyName("data")] List<MetaAccount> Data,
        [property: JsonPropertyName("paging")] MetaPaging? Paging);

    private sealed record MetaAccount(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("account_id")] string? AccountId,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("currency")] string? Currency,
        [property: JsonPropertyName("timezone_name")] string? TimeZoneName,
        [property: JsonPropertyName("account_status")] int? AccountStatus);

    private sealed record MetaPaging(
        [property: JsonPropertyName("cursors")] MetaPagingCursors? Cursors);

    private sealed record MetaPagingCursors(
        [property: JsonPropertyName("after")] string? After);

    private sealed record MetaGraphApiErrorResponse(
        [property: JsonPropertyName("error")] MetaGraphApiError? Error);

    private sealed record MetaGraphApiError(
        [property: JsonPropertyName("code")] int? Code,
        [property: JsonPropertyName("message")] string? Message);
}
