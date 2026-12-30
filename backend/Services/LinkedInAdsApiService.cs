using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MandalAds.Api.Data;
using MandalAds.Api.DTOs;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace MandalAds.Api.Services;

public sealed class LinkedInAdsApiService : ILinkedInAdsApiService
{
    private const int ConnectionId = 1;
    private const string BaseUrl = "https://api.linkedin.com/rest";
    private static readonly string[] CampaignGroupStatuses =
    [
        "ACTIVE",
        "PAUSED",
        "DRAFT",
        "ARCHIVED",
        "CANCELED",
        "PENDING_DELETION",
        "REMOVED"
    ];
    private static readonly string[] CampaignStatuses =
    [
        "ACTIVE",
        "PAUSED",
        "DRAFT",
        "ARCHIVED",
        "COMPLETED",
        "CANCELED",
        "PENDING_DELETION",
        "REMOVED"
    ];

    private readonly HttpClient _httpClient;
    private readonly AdsDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _tokenProtector;

    public LinkedInAdsApiService(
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

    public async Task<IReadOnlyList<LinkedInAdsAccountResponse>> ListAccountsAsync(
        CancellationToken cancellationToken)
    {
        var elements = await GetAllElementsAsync(
            "/adAccounts",
            null,
            cancellationToken);

        return elements
            .Select(element => new LinkedInAdsAccountResponse(
                GetString(element, "id"),
                GetString(element, "name"),
                GetString(element, "currency"),
                GetString(element, "status")))
            .Where(account => !string.IsNullOrWhiteSpace(account.Id))
            .ToArray();
    }

    public async Task<IReadOnlyList<LinkedInAdsCampaignGroupResponse>>
        ListCampaignGroupsAsync(
            string accountId,
            CancellationToken cancellationToken)
    {
        EnsureNumericId(accountId, "account");
        var elements = await GetAllElementsAsync(
            $"/adAccounts/{accountId}/adCampaignGroups",
            CampaignGroupStatuses,
            cancellationToken);

        return elements
            .Select(element => new LinkedInAdsCampaignGroupResponse(
                GetString(element, "id"),
                GetString(element, "name"),
                GetString(element, "status")))
            .Where(group => !string.IsNullOrWhiteSpace(group.Id))
            .ToArray();
    }

    public async Task<IReadOnlyList<LinkedInAdsCampaignResponse>> ListCampaignsAsync(
        string accountId,
        CancellationToken cancellationToken)
    {
        EnsureNumericId(accountId, "account");
        var elements = await GetAllElementsAsync(
            $"/adAccounts/{accountId}/adCampaigns",
            CampaignStatuses,
            cancellationToken);

        return elements
            .Select(ParseCampaign)
            .Where(campaign => !string.IsNullOrWhiteSpace(campaign.Id))
            .ToArray();
    }

    public async Task<LinkedInAdsCampaignResponse> CreateCampaignAsync(
        CreateLinkedInAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        EnsureNumericId(request.AccountId, "account");
        EnsureNumericId(request.CampaignGroupId, "campaign group");

        var location = request.LocationUrn.Trim();
        var payload = new Dictionary<string, object>
        {
            ["account"] = $"urn:li:sponsoredAccount:{request.AccountId}",
            ["campaignGroup"] = $"urn:li:sponsoredCampaignGroup:{request.CampaignGroupId}",
            ["associatedEntity"] = request.AssociatedEntityUrn.Trim(),
            ["name"] = request.Name.Trim(),
            ["objectiveType"] = request.ObjectiveType,
            ["format"] = request.Format,
            ["costType"] = request.CostType,
            ["dailyBudget"] = new
            {
                amount = FormatAmount(request.DailyBudget),
                currencyCode = request.CurrencyCode.ToUpperInvariant()
            },
            ["unitCost"] = new
            {
                amount = FormatAmount(request.UnitCost),
                currencyCode = request.CurrencyCode.ToUpperInvariant()
            },
            ["locale"] = new
            {
                country = request.Country.ToUpperInvariant(),
                language = request.Language.ToLowerInvariant()
            },
            ["targetingCriteria"] = new
            {
                include = new
                {
                    and = new[]
                    {
                        new
                        {
                            or = new Dictionary<string, string[]>
                            {
                                ["urn:li:adTargetingFacet:locations"] = [location]
                            }
                        }
                    }
                }
            },
            ["type"] = "SPONSORED_UPDATES",
            ["status"] = "PAUSED",
            ["politicalIntent"] = request.PoliticalIntent,
            ["audienceExpansionEnabled"] = request.AudienceExpansionEnabled,
            ["creativeSelection"] = request.CreativeSelection,
            ["offsiteDeliveryEnabled"] = request.OffsiteDeliveryEnabled,
            ["connectedTelevisionOnly"] = request.ConnectedTelevisionOnly,
            ["optimizationTargetType"] = request.OptimizationTargetType,
            ["pacingStrategy"] = request.PacingStrategy
        };
        if (request.ScheduleStart is not null && request.ScheduleEnd is not null)
        {
            payload["runSchedule"] = new
            {
                start = request.ScheduleStart.Value,
                end = request.ScheduleEnd.Value
            };
        }

        using var response = await SendAsync(
            HttpMethod.Post,
            $"/adAccounts/{request.AccountId}/adCampaigns",
            payload,
            cancellationToken);

        var id = response.Headers.TryGetValues("x-restli-id", out var values)
            ? values.FirstOrDefault()
            : null;
        id = ExtractNumericId(id);
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new LinkedInAdsApiException(
                "LinkedIn created the campaign but did not return its campaign ID.",
                StatusCodes.Status502BadGateway);
        }

        return new LinkedInAdsCampaignResponse(
            id,
            request.Name.Trim(),
            "PAUSED",
            request.ObjectiveType,
            request.CostType,
            request.CampaignGroupId,
            FormatAmount(request.DailyBudget),
            request.CurrencyCode.ToUpperInvariant());
    }

    public async Task UpdateCampaignAsync(
        string accountId,
        string campaignId,
        UpdateLinkedInAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        EnsureNumericId(accountId, "account");
        EnsureNumericId(campaignId, "campaign");

        var updates = new Dictionary<string, object>();
        if (request.Name is not null)
        {
            updates["name"] = request.Name.Trim();
        }

        if (request.Status is not null)
        {
            updates["status"] = request.Status;
        }

        if (request.DailyBudget is not null)
        {
            updates["dailyBudget"] = new
            {
                amount = FormatAmount(request.DailyBudget.Value),
                currencyCode = request.CurrencyCode?.ToUpperInvariant()
            };
        }

        if (updates.Count == 0)
        {
            throw new LinkedInAdsApiException(
                "Provide at least one campaign field to update.",
                StatusCodes.Status400BadRequest);
        }

        var payload = new Dictionary<string, object>
        {
            ["patch"] = new Dictionary<string, object>
            {
                ["$set"] = updates
            }
        };

        using var response = await SendAsync(
            HttpMethod.Post,
            $"/adAccounts/{accountId}/adCampaigns/{campaignId}",
            payload,
            cancellationToken,
            partialUpdate: true);
    }

    public async Task DeleteCampaignAsync(
        string accountId,
        string campaignId,
        CancellationToken cancellationToken)
    {
        EnsureNumericId(accountId, "account");
        EnsureNumericId(campaignId, "campaign");

        using var response = await SendAsync(
            HttpMethod.Delete,
            $"/adAccounts/{accountId}/adCampaigns/{campaignId}",
            null,
            cancellationToken);
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        var connection = await _db.LinkedInAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);
        if (connection is null)
        {
            return;
        }

        _db.LinkedInAdsConnections.Remove(connection);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<JsonElement>> GetAllElementsAsync(
        string path,
        IReadOnlyList<string>? statuses,
        CancellationToken cancellationToken)
    {
        var elements = new List<JsonElement>();
        var seenPageTokens = new HashSet<string>(StringComparer.Ordinal);
        string? pageToken = null;

        do
        {
            var query = new Dictionary<string, string?>
            {
                ["q"] = "search",
                ["pageSize"] = "1000"
            };
            var requestPath = QueryHelpers.AddQueryString(path, query);
            if (statuses is not null)
            {
                requestPath +=
                    $"&search=(status:(values:List({string.Join(',', statuses)})))";
            }

            if (pageToken is not null)
            {
                requestPath = QueryHelpers.AddQueryString(
                    requestPath,
                    "pageToken",
                    pageToken);
            }

            using var response = await SendAsync(
                HttpMethod.Get,
                requestPath,
                null,
                cancellationToken);
            JsonDocument document;
            try
            {
                document = await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(cancellationToken),
                    cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new LinkedInAdsApiException(
                    "LinkedIn returned an invalid list response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            using (document)
            {
                if (!document.RootElement.TryGetProperty("elements", out var page) ||
                    page.ValueKind != JsonValueKind.Array)
                {
                    throw new LinkedInAdsApiException(
                        "LinkedIn returned an unexpected list response.",
                        StatusCodes.Status502BadGateway);
                }

                elements.AddRange(
                    page.EnumerateArray().Select(element => element.Clone()));
                pageToken = null;
                if (document.RootElement.TryGetProperty("metadata", out var metadata) &&
                    metadata.TryGetProperty("nextPageToken", out var nextPageToken) &&
                    nextPageToken.ValueKind == JsonValueKind.String)
                {
                    pageToken = nextPageToken.GetString();
                }
            }

            if (!string.IsNullOrWhiteSpace(pageToken) &&
                !seenPageTokens.Add(pageToken))
            {
                throw new LinkedInAdsApiException(
                    "LinkedIn returned a repeated pagination token.",
                    StatusCodes.Status502BadGateway);
            }
        }
        while (!string.IsNullOrWhiteSpace(pageToken));

        return elements;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        object? payload,
        CancellationToken cancellationToken,
        bool partialUpdate = false)
    {
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var version = _configuration["LinkedInAds:MarketingApiVersion"];
        if (version is null ||
            version.Length != 6 ||
            !version.All(char.IsAsciiDigit))
        {
            throw new LinkedInAdsApiException(
                "Set LinkedInAds:MarketingApiVersion to a supported YYYYMM version.",
                StatusCodes.Status503ServiceUnavailable);
        }

        using var request = new HttpRequestMessage(
            method,
            path.StartsWith("https://", StringComparison.Ordinal)
                ? path
                : $"{BaseUrl}{path}");
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.TryAddWithoutValidation("Linkedin-Version", version);
        request.Headers.TryAddWithoutValidation(
            "X-Restli-Protocol-Version",
            "2.0.0");
        if (partialUpdate)
        {
            request.Headers.TryAddWithoutValidation(
                "X-RestLi-Method",
                "PARTIAL_UPDATE");
        }

        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload);
        }

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new LinkedInAdsApiException(
                "Could not reach LinkedIn's Marketing API.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            var providerMessage = await ReadProviderErrorAsync(
                response,
                cancellationToken);
            var statusCode = response.StatusCode switch
            {
                System.Net.HttpStatusCode.BadRequest =>
                    StatusCodes.Status400BadRequest,
                System.Net.HttpStatusCode.Unauthorized =>
                    StatusCodes.Status401Unauthorized,
                System.Net.HttpStatusCode.Forbidden =>
                    StatusCodes.Status403Forbidden,
                System.Net.HttpStatusCode.NotFound =>
                    StatusCodes.Status404NotFound,
                System.Net.HttpStatusCode.Conflict =>
                    StatusCodes.Status409Conflict,
                System.Net.HttpStatusCode.TooManyRequests =>
                    StatusCodes.Status429TooManyRequests,
                _ => StatusCodes.Status502BadGateway
            };
            throw new LinkedInAdsApiException(
                string.IsNullOrWhiteSpace(providerMessage)
                    ? "LinkedIn's Marketing API rejected the request."
                    : providerMessage,
                statusCode);
        }
    }

    private async Task<string> GetAccessTokenAsync(
        CancellationToken cancellationToken)
    {
        var connection = await _db.LinkedInAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);
        if (connection is null)
        {
            throw new LinkedInAdsApiException(
                "Connect a LinkedIn Ads account before using this feature.",
                StatusCodes.Status409Conflict);
        }

        if (connection.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            throw new LinkedInAdsApiException(
                "The LinkedIn Ads access token has expired. Reconnect the account.",
                StatusCodes.Status401Unauthorized);
        }

        try
        {
            return _tokenProtector.Unprotect(connection.EncryptedAccessToken);
        }
        catch (System.Security.Cryptography.CryptographicException exception)
        {
            throw new LinkedInAdsApiException(
                "The saved LinkedIn Ads token could not be decrypted. Reconnect the account.",
                StatusCodes.Status409Conflict,
                exception);
        }
    }

    private static LinkedInAdsCampaignResponse ParseCampaign(JsonElement element)
    {
        var budget = element.TryGetProperty("dailyBudget", out var dailyBudget)
            ? dailyBudget
            : default;
        var groupUrn = GetString(element, "campaignGroup");
        return new LinkedInAdsCampaignResponse(
            GetString(element, "id"),
            GetString(element, "name"),
            GetString(element, "status"),
            GetString(element, "objectiveType"),
            GetString(element, "costType"),
            ExtractNumericId(groupUrn) ?? string.Empty,
            GetString(budget, "amount"),
            GetString(budget, "currencyCode"));
    }

    private static string GetString(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(name, out var value))
        {
            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.Number => value.ToString(),
                _ => string.Empty
            };
        }

        return string.Empty;
    }

    private static string FormatAmount(decimal amount) =>
        amount.ToString("0.##", CultureInfo.InvariantCulture);

    private static string? ExtractNumericId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var separator = value.LastIndexOf(':');
        var id = separator >= 0 ? value[(separator + 1)..] : value;
        return id.All(char.IsAsciiDigit) ? id : null;
    }

    private static void EnsureNumericId(string value, string field)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > 20 ||
            !value.All(char.IsAsciiDigit))
        {
            throw new LinkedInAdsApiException(
                $"The {field} ID must contain only digits.",
                StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<string?> ReadProviderErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            return GetString(document.RootElement, "message");
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
