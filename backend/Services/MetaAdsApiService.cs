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
    private static readonly HashSet<string> SupportedObjectives =
        new(StringComparer.Ordinal)
        {
            "OUTCOME_AWARENESS",
            "OUTCOME_TRAFFIC",
            "OUTCOME_ENGAGEMENT",
            "OUTCOME_LEADS",
            "OUTCOME_APP_PROMOTION",
            "OUTCOME_SALES"
        };
    private static readonly HashSet<string> SupportedSpecialAdCategories =
        new(StringComparer.Ordinal)
        {
            "HOUSING",
            "EMPLOYMENT",
            "FINANCIAL_PRODUCTS_SERVICES",
            "ISSUES_ELECTIONS_POLITICS"
        };
    private static readonly HashSet<string> SupportedReportDatePresets =
        new(StringComparer.Ordinal)
        {
            "last_7d",
            "last_30d",
            "last_90d",
            "this_month",
            "last_month"
        };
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

    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        var connection = await _db.MetaAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);

        if (connection is null)
        {
            return;
        }

        _db.MetaAdsConnections.Remove(connection);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MetaAdsAccountResponse>> ListAccountsAsync(
        CancellationToken cancellationToken)
    {
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var graphApiVersion = GetGraphApiVersion();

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

    public async Task<IReadOnlyList<MetaAdsCampaignResponse>> ListCampaignsAsync(
        string accountId,
        CancellationToken cancellationToken)
    {
        var graphAccountId = NormalizeAccountId(accountId);
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var graphApiVersion = GetGraphApiVersion();
        var endpoint =
            $"https://graph.facebook.com/{graphApiVersion}/{graphAccountId}/campaigns";
        var campaigns = new List<MetaAdsCampaignResponse>();
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;

        while (true)
        {
            var query = new Dictionary<string, string?>
            {
                ["fields"] = "id,name,objective,status,effective_status,created_time",
                ["limit"] = "100"
            };
            if (cursor is not null)
            {
                query["after"] = cursor;
            }

            var page = await GetCampaignPageAsync(
                QueryHelpers.AddQueryString(endpoint, query),
                accessToken,
                cancellationToken);

            foreach (var campaign in page.Data)
            {
                if (string.IsNullOrWhiteSpace(campaign.Id))
                {
                    throw new MetaAdsApiException(
                        "Meta returned a campaign without an ID.",
                        StatusCodes.Status502BadGateway);
                }

                campaigns.Add(new MetaAdsCampaignResponse(
                    campaign.Id,
                    campaign.Name,
                    campaign.Objective,
                    campaign.Status,
                    campaign.EffectiveStatus,
                    campaign.CreatedTime));
            }

            cursor = page.Paging?.Cursors?.After;
            if (string.IsNullOrWhiteSpace(cursor))
            {
                break;
            }

            if (!seenCursors.Add(cursor))
            {
                throw new MetaAdsApiException(
                    "Meta returned a repeated campaign page cursor.",
                    StatusCodes.Status502BadGateway);
            }
        }

        return campaigns;
    }

    public async Task<IReadOnlyList<MetaAdsCampaignInsightResponse>>
        GetCampaignInsightsAsync(
            string accountId,
            string datePreset,
            CancellationToken cancellationToken)
    {
        var graphAccountId = NormalizeAccountId(accountId);
        var normalizedDatePreset = datePreset.Trim().ToLowerInvariant();
        if (!SupportedReportDatePresets.Contains(normalizedDatePreset))
        {
            throw new MetaAdsApiException(
                "datePreset must be one of: last_7d, last_30d, last_90d, this_month, or last_month.",
                StatusCodes.Status400BadRequest);
        }

        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var graphApiVersion = GetGraphApiVersion();
        var endpoint =
            $"https://graph.facebook.com/{graphApiVersion}/{graphAccountId}/insights";
        var insights = new List<MetaAdsCampaignInsightResponse>();
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;

        while (true)
        {
            var query = new Dictionary<string, string?>
            {
                ["level"] = "campaign",
                ["date_preset"] = normalizedDatePreset,
                ["fields"] = "campaign_id,campaign_name,impressions,reach,clicks,spend,cpc,ctr,frequency,date_start,date_stop",
                ["limit"] = "100"
            };
            if (cursor is not null)
            {
                query["after"] = cursor;
            }

            var page = await GetCampaignInsightPageAsync(
                QueryHelpers.AddQueryString(endpoint, query),
                accessToken,
                cancellationToken);

            foreach (var insight in page.Data)
            {
                if (string.IsNullOrWhiteSpace(insight.CampaignId))
                {
                    throw new MetaAdsApiException(
                        "Meta returned campaign insights without a campaign ID.",
                        StatusCodes.Status502BadGateway);
                }

                insights.Add(new MetaAdsCampaignInsightResponse(
                    insight.CampaignId,
                    insight.CampaignName,
                    insight.Impressions,
                    insight.Reach,
                    insight.Clicks,
                    insight.Spend,
                    insight.CostPerClick,
                    insight.ClickThroughRate,
                    insight.Frequency,
                    insight.DateStart,
                    insight.DateStop));
            }

            cursor = page.Paging?.Cursors?.After;
            if (string.IsNullOrWhiteSpace(cursor))
            {
                break;
            }

            if (!seenCursors.Add(cursor))
            {
                throw new MetaAdsApiException(
                    "Meta returned a repeated campaign insights page cursor.",
                    StatusCodes.Status502BadGateway);
            }
        }

        return insights;
    }

    public async Task<MetaAdsCampaignResponse> CreateCampaignAsync(
        CreateMetaAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var graphAccountId = NormalizeAccountId(request.AccountId);
        var validatedRequest = ValidateCreateCampaignRequest(request);
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var graphApiVersion = GetGraphApiVersion();
        var endpoint =
            $"https://graph.facebook.com/{graphApiVersion}/{graphAccountId}/campaigns";

        using var requestContent = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["name"] = validatedRequest.Name,
                ["objective"] = validatedRequest.Objective,
                ["status"] = validatedRequest.Status,
                ["special_ad_categories"] =
                    JsonSerializer.Serialize(validatedRequest.SpecialAdCategories),
                ["is_adset_budget_sharing_enabled"] = "0"
            });
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = requestContent
        };
        httpRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await SendGraphApiRequestAsync(
            httpRequest,
            "Could not reach the Meta Graph API.",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateGraphApiExceptionAsync(
                response,
                "Meta rejected the campaign creation request.",
                cancellationToken);
        }

        MetaCampaignCreateResult? result;
        try
        {
            result = await response.Content
                .ReadFromJsonAsync<MetaCampaignCreateResult>(
                    cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new MetaAdsApiException(
                "Meta returned an invalid campaign creation response.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        if (string.IsNullOrWhiteSpace(result?.Id))
        {
            throw new MetaAdsApiException(
                "Meta's campaign creation response did not contain a campaign ID.",
                StatusCodes.Status502BadGateway);
        }

        return new MetaAdsCampaignResponse(
            result.Id,
            validatedRequest.Name,
            validatedRequest.Objective,
            validatedRequest.Status,
            null,
            null);
    }

    public async Task<MetaAdsCampaignResponse> UpdateCampaignAsync(
        string campaignId,
        UpdateMetaAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedCampaignId = NormalizeCampaignId(campaignId);
        var updates = ValidateUpdateCampaignRequest(request);
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var graphApiVersion = GetGraphApiVersion();
        var endpoint =
            $"https://graph.facebook.com/{graphApiVersion}/{normalizedCampaignId}";
        var parameters = new Dictionary<string, string>();
        if (updates.Name is not null)
        {
            parameters["name"] = updates.Name;
        }

        if (updates.Status is not null)
        {
            parameters["status"] = updates.Status;
        }

        using var requestContent = new FormUrlEncodedContent(parameters);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = requestContent
        };
        httpRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await SendGraphApiRequestAsync(
            httpRequest,
            "Could not reach the Meta Graph API.",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateGraphApiExceptionAsync(
                response,
                "Meta rejected the campaign update request.",
                cancellationToken);
        }

        MetaCampaignUpdateResult? result;
        try
        {
            result = await response.Content
                .ReadFromJsonAsync<MetaCampaignUpdateResult>(
                    cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new MetaAdsApiException(
                "Meta returned an invalid campaign update response.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        if (result?.Success is not true)
        {
            throw new MetaAdsApiException(
                "Meta did not confirm that the campaign was updated.",
                StatusCodes.Status502BadGateway);
        }

        return new MetaAdsCampaignResponse(
            normalizedCampaignId,
            updates.Name,
            null,
            updates.Status,
            null,
            null);
    }

    private async Task<MetaAccountPage> GetAccountPageAsync(
        string requestUri,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await SendGraphApiRequestAsync(
            request,
            "Could not reach the Meta Graph API.",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateGraphApiExceptionAsync(
                response,
                "Meta rejected the ad accounts request.",
                cancellationToken);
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

    private async Task<MetaCampaignPage> GetCampaignPageAsync(
        string requestUri,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await SendGraphApiRequestAsync(
            request,
            "Could not reach the Meta Graph API.",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateGraphApiExceptionAsync(
                response,
                "Meta rejected the campaigns request.",
                cancellationToken);
        }

        MetaCampaignPage? page;
        try
        {
            page = await response.Content
                .ReadFromJsonAsync<MetaCampaignPage>(
                    cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new MetaAdsApiException(
                "Meta returned an invalid campaigns response.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        var campaigns = page?.Data;
        if (page is null || campaigns is null)
        {
            throw new MetaAdsApiException(
                "Meta's campaigns response did not contain campaign data.",
                StatusCodes.Status502BadGateway);
        }

        return new MetaCampaignPage(campaigns, page.Paging);
    }

    private async Task<MetaCampaignInsightPage> GetCampaignInsightPageAsync(
        string requestUri,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await SendGraphApiRequestAsync(
            request,
            "Could not reach the Meta Graph API.",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateGraphApiExceptionAsync(
                response,
                "Meta rejected the campaign insights request.",
                cancellationToken);
        }

        MetaCampaignInsightPage? page;
        try
        {
            page = await response.Content
                .ReadFromJsonAsync<MetaCampaignInsightPage>(
                    cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new MetaAdsApiException(
                "Meta returned an invalid campaign insights response.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        var data = page?.Data;
        if (page is null || data is null)
        {
            throw new MetaAdsApiException(
                "Meta's campaign insights response did not contain data.",
                StatusCodes.Status502BadGateway);
        }

        return new MetaCampaignInsightPage(data, page.Paging);
    }

    private async Task<string> GetAccessTokenAsync(
        CancellationToken cancellationToken)
    {
        var connection = await _db.MetaAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);

        if (connection is null)
        {
            throw new MetaAdsApiException(
                "Connect a Meta Ads account before requesting account data.",
                StatusCodes.Status409Conflict);
        }

        if (connection.ExpiresAtUtc is not null &&
            connection.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            throw new MetaAdsApiException(
                "The Meta access token has expired. Reconnect your Meta Ads account.",
                StatusCodes.Status401Unauthorized);
        }

        try
        {
            return _tokenProtector.Unprotect(
                connection.EncryptedAccessToken);
        }
        catch (CryptographicException exception)
        {
            throw new MetaAdsApiException(
                "The stored Meta access token could not be decrypted. Reconnect your Meta Ads account.",
                StatusCodes.Status500InternalServerError,
                exception);
        }
    }

    private string GetGraphApiVersion()
    {
        var graphApiVersion = _configuration["MetaAds:GraphApiVersion"];
        if (graphApiVersion is null ||
            !MetaAdsGraphApiVersion.IsValid(graphApiVersion))
        {
            throw new MetaAdsApiException(
                "Set MetaAds:GraphApiVersion to a valid version such as v27.0.",
                StatusCodes.Status503ServiceUnavailable);
        }

        return graphApiVersion;
    }

    private static string NormalizeAccountId(string? accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId))
        {
            throw new MetaAdsApiException(
                "Provide a Meta ad account ID.",
                StatusCodes.Status400BadRequest);
        }

        var numericAccountId = accountId.Trim();
        if (numericAccountId.StartsWith("act_", StringComparison.OrdinalIgnoreCase))
        {
            numericAccountId = numericAccountId[4..];
        }

        if (numericAccountId.Length is 0 or > 20 ||
            !numericAccountId.All(character => character is >= '0' and <= '9'))
        {
            throw new MetaAdsApiException(
                "Account ID must be a numeric Meta ad account ID, optionally prefixed with act_.",
                StatusCodes.Status400BadRequest);
        }

        return $"act_{numericAccountId}";
    }

    private static string NormalizeCampaignId(string? campaignId)
    {
        if (string.IsNullOrWhiteSpace(campaignId))
        {
            throw new MetaAdsApiException(
                "Provide a Meta campaign ID.",
                StatusCodes.Status400BadRequest);
        }

        var normalizedCampaignId = campaignId.Trim();
        if (normalizedCampaignId.Length > 20 ||
            !normalizedCampaignId.All(character => character is >= '0' and <= '9'))
        {
            throw new MetaAdsApiException(
                "Campaign ID must contain only digits.",
                StatusCodes.Status400BadRequest);
        }

        return normalizedCampaignId;
    }

    private static ValidatedMetaCampaignUpdate ValidateUpdateCampaignRequest(
        UpdateMetaAdsCampaignRequest request)
    {
        string? name = null;
        if (request.Name is not null)
        {
            name = request.Name.Trim();
            if (name.Length is 0 or > 255)
            {
                throw new MetaAdsApiException(
                    "Campaign name must contain between 1 and 255 characters.",
                    StatusCodes.Status400BadRequest);
            }
        }

        var status = request.Status?.Trim().ToUpperInvariant();
        if (status is not null && status is not ("ACTIVE" or "PAUSED"))
        {
            throw new MetaAdsApiException(
                "Campaign status must be ACTIVE or PAUSED.",
                StatusCodes.Status400BadRequest);
        }

        if (name is null && status is null)
        {
            throw new MetaAdsApiException(
                "Provide at least one campaign field to update: name or status.",
                StatusCodes.Status400BadRequest);
        }

        return new ValidatedMetaCampaignUpdate(name, status);
    }

    private static ValidatedMetaCampaignRequest ValidateCreateCampaignRequest(
        CreateMetaAdsCampaignRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255)
        {
            throw new MetaAdsApiException(
                "Campaign name must contain between 1 and 255 characters.",
                StatusCodes.Status400BadRequest);
        }

        var objective = request.Objective?.Trim().ToUpperInvariant();
        if (objective is null || !SupportedObjectives.Contains(objective))
        {
            throw new MetaAdsApiException(
                "Choose a supported Meta campaign objective.",
                StatusCodes.Status400BadRequest);
        }

        var status = request.Status?.Trim().ToUpperInvariant();
        if (status is not "PAUSED")
        {
            throw new MetaAdsApiException(
                "Meta campaigns must be created with status PAUSED. Set up the campaign's ad set and ad before activating it.",
                StatusCodes.Status400BadRequest);
        }

        if (request.SpecialAdCategories is null)
        {
            throw new MetaAdsApiException(
                "Provide specialAdCategories as an array. Use an empty array if no special category applies.",
                StatusCodes.Status400BadRequest);
        }

        var categories = new List<string>(request.SpecialAdCategories.Count);
        foreach (var category in request.SpecialAdCategories)
        {
            var normalizedCategory = category?.Trim().ToUpperInvariant();
            if (normalizedCategory is null ||
                !SupportedSpecialAdCategories.Contains(normalizedCategory) ||
                categories.Contains(normalizedCategory, StringComparer.Ordinal))
            {
                throw new MetaAdsApiException(
                    "Special ad categories must be unique supported values: HOUSING, EMPLOYMENT, FINANCIAL_PRODUCTS_SERVICES, or ISSUES_ELECTIONS_POLITICS.",
                    StatusCodes.Status400BadRequest);
            }

            categories.Add(normalizedCategory);
        }

        return new ValidatedMetaCampaignRequest(
            name,
            objective,
            status,
            categories);
    }

    private async Task<HttpResponseMessage> SendGraphApiRequestAsync(
        HttpRequestMessage request,
        string failureMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new MetaAdsApiException(
                failureMessage,
                StatusCodes.Status502BadGateway,
                exception);
        }
    }

    private static async Task<MetaAdsApiException> CreateGraphApiExceptionAsync(
        HttpResponseMessage response,
        string fallbackMessage,
        CancellationToken cancellationToken)
    {
        var error = await ReadGraphApiErrorAsync(
            response,
            cancellationToken);
        var detail = error?.UserMessage ?? error?.Message ?? fallbackMessage;
        var diagnosticParts = new List<string>();
        if (error?.Code is not null)
        {
            diagnosticParts.Add($"Meta error code {error.Code}");
        }

        if (error?.Subcode is not null)
        {
            diagnosticParts.Add($"subcode {error.Subcode}");
        }

        if (!string.IsNullOrWhiteSpace(error?.TraceId))
        {
            diagnosticParts.Add($"trace ID {error.TraceId}");
        }

        if (diagnosticParts.Count > 0)
        {
            detail = $"{detail} ({string.Join(", ", diagnosticParts)}.)";
        }

        return new MetaAdsApiException(
            detail,
            GetApiErrorStatusCode(response.StatusCode, error?.Code));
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
        if (responseStatusCode == HttpStatusCode.NotFound)
        {
            return StatusCodes.Status404NotFound;
        }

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

        if (errorCode == 100)
        {
            return StatusCodes.Status400BadRequest;
        }

        if (responseStatusCode == HttpStatusCode.TooManyRequests ||
            errorCode is 4 or 17 or 32 or 613 or 80004)
        {
            return StatusCodes.Status429TooManyRequests;
        }

        return StatusCodes.Status502BadGateway;
    }

    private sealed record ValidatedMetaCampaignRequest(
        string Name,
        string Objective,
        string Status,
        IReadOnlyList<string> SpecialAdCategories);

    private sealed record ValidatedMetaCampaignUpdate(
        string? Name,
        string? Status);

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

    private sealed record MetaCampaignPage(
        [property: JsonPropertyName("data")] List<MetaCampaign> Data,
        [property: JsonPropertyName("paging")] MetaPaging? Paging);

    private sealed record MetaCampaign(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("objective")] string? Objective,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("effective_status")] string? EffectiveStatus,
        [property: JsonPropertyName("created_time")] string? CreatedTime);

    private sealed record MetaCampaignInsightPage(
        [property: JsonPropertyName("data")] List<MetaCampaignInsight> Data,
        [property: JsonPropertyName("paging")] MetaPaging? Paging);

    private sealed record MetaCampaignInsight(
        [property: JsonPropertyName("campaign_id")] string? CampaignId,
        [property: JsonPropertyName("campaign_name")] string? CampaignName,
        [property: JsonPropertyName("impressions")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? Impressions,
        [property: JsonPropertyName("reach")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? Reach,
        [property: JsonPropertyName("clicks")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? Clicks,
        [property: JsonPropertyName("spend")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        decimal? Spend,
        [property: JsonPropertyName("cpc")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        decimal? CostPerClick,
        [property: JsonPropertyName("ctr")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        decimal? ClickThroughRate,
        [property: JsonPropertyName("frequency")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        decimal? Frequency,
        [property: JsonPropertyName("date_start")] string? DateStart,
        [property: JsonPropertyName("date_stop")] string? DateStop);

    private sealed record MetaCampaignCreateResult(
        [property: JsonPropertyName("id")] string? Id);

    private sealed record MetaCampaignUpdateResult(
        [property: JsonPropertyName("success")] bool? Success);

    private sealed record MetaPaging(
        [property: JsonPropertyName("cursors")] MetaPagingCursors? Cursors);

    private sealed record MetaPagingCursors(
        [property: JsonPropertyName("after")] string? After);

    private sealed record MetaGraphApiErrorResponse(
        [property: JsonPropertyName("error")] MetaGraphApiError? Error);

    private sealed record MetaGraphApiError(
        [property: JsonPropertyName("code")] int? Code,
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("error_subcode")] int? Subcode,
        [property: JsonPropertyName("error_user_msg")] string? UserMessage,
        [property: JsonPropertyName("fbtrace_id")] string? TraceId);
}
