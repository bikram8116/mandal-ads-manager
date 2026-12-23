using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MandalAds.Api.Data;
using MandalAds.Api.DTOs;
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

        if (string.IsNullOrWhiteSpace(clientId) ||
     string.IsNullOrWhiteSpace(clientSecret))
        {
            throw new GoogleAdsApiException(
                "Set GoogleAds:ClientId and GoogleAds:ClientSecret.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var accessToken = await GetAccessTokenAsync(
            clientId,
            clientSecret,
            cancellationToken);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            GoogleAdsApiEndpoint);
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
            throw new GoogleAdsApiException(
                "Could not reach the Google Ads API.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var errorDetail = await ReadGoogleAdsErrorDetailAsync(
                    response,
                    cancellationToken);
                throw new GoogleAdsApiException(
                    errorDetail,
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

    public async Task<IReadOnlyList<GoogleAdsCampaignResponse>> ListCampaignsAsync(
        string customerId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(customerId) ||
            !customerId.All(character => character is >= '0' and <= '9'))
        {
            throw new GoogleAdsApiException(
                "Customer ID must contain only digits.",
                StatusCodes.Status400BadRequest);
        }

        var clientId = _configuration["GoogleAds:ClientId"];
        var clientSecret = _configuration["GoogleAds:ClientSecret"];
        if (string.IsNullOrWhiteSpace(clientId) ||
     string.IsNullOrWhiteSpace(clientSecret))
        {
            throw new GoogleAdsApiException(
                "Set GoogleAds:ClientId and GoogleAds:ClientSecret.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var accessToken = await GetAccessTokenAsync(
            clientId,
            clientSecret,
            cancellationToken);
        var query = """
            SELECT
              campaign.id,
              campaign.name,
              campaign.status,
              campaign.advertising_channel_type,
              campaign_budget.amount_micros
            FROM campaign
            WHERE campaign.status != 'REMOVED'
            ORDER BY campaign.id
            """;

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://googleads.googleapis.com/v26/customers/{customerId}/googleAds:search")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { query }),
                Encoding.UTF8,
                "application/json")
        };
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
            throw new GoogleAdsApiException(
                "Could not reach the Google Ads API.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var errorDetail = await ReadGoogleAdsErrorDetailAsync(
                    response,
                    cancellationToken);
                throw new GoogleAdsApiException(
                    errorDetail,
                    StatusCodes.Status502BadGateway);
            }

            SearchCampaignsResponse? result;
            try
            {
                result = await response.Content
                    .ReadFromJsonAsync<SearchCampaignsResponse>(
                        cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new GoogleAdsApiException(
                    "Google Ads API returned an invalid campaign response.",
                    StatusCodes.Status502BadGateway,
                    exception);
            }

            return (result?.Results ?? [])
                .Select(MapCampaign)
                .ToArray();
        }
    }

    public async Task UpdateCampaignAsync(
        string campaignId,
        UpdateGoogleAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(campaignId) ||
            campaignId.Length > 20 ||
            !campaignId.All(character => character is >= '0' and <= '9') ||
            string.IsNullOrWhiteSpace(request.CustomerId) ||
            request.CustomerId.Length > 20 ||
            !request.CustomerId.All(character => character is >= '0' and <= '9'))
        {
            throw new GoogleAdsApiException(
                "Campaign ID and customerId must contain only digits.",
                StatusCodes.Status400BadRequest);
        }

        var clientId = _configuration["GoogleAds:ClientId"];
        var clientSecret = _configuration["GoogleAds:ClientSecret"];
        if (string.IsNullOrWhiteSpace(clientId) ||
            string.IsNullOrWhiteSpace(clientSecret))
        {
            throw new GoogleAdsApiException(
                "Set GoogleAds:ClientId and GoogleAds:ClientSecret.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var accessToken = await GetAccessTokenAsync(
            clientId,
            clientSecret,
            cancellationToken);
        var customerId = request.CustomerId;
        var campaign = await GetCampaignForUpdateAsync(
    customerId,
    campaignId,
    accessToken,
    cancellationToken);
        var operations = new List<object>();

        if (request.Name is not null || request.Status is not null)
        {
            var campaignUpdate = new Dictionary<string, object>
            {
                ["resourceName"] = campaign.CampaignResourceName
            };
            var campaignUpdateMask = new List<string>();

            if (request.Name is not null)
            {
                campaignUpdate["name"] = request.Name;
                campaignUpdateMask.Add("name");
            }

            if (request.Status is not null)
            {
                campaignUpdate["status"] = request.Status;
                campaignUpdateMask.Add("status");
            }

            operations.Add(new
            {
                campaignOperation = new
                {
                    update = campaignUpdate,
                    updateMask = string.Join(",", campaignUpdateMask)
                }
            });
        }

        if (request.BudgetMicros is not null)
        {
            if (campaign.ExplicitlyShared)
            {
                throw new GoogleAdsApiException(
                    "This campaign uses a shared budget. This endpoint only updates non-shared campaign budgets to avoid affecting other campaigns.",
                    StatusCodes.Status409Conflict);
            }

            operations.Add(new
            {
                campaignBudgetOperation = new
                {
                    update = new Dictionary<string, object>
                    {
                        ["resourceName"] = campaign.BudgetResourceName,
                        ["amountMicros"] = request.BudgetMicros.Value.ToString(
                            CultureInfo.InvariantCulture)
                    },
                    updateMask = "amountMicros"
                }
            });
        }

        var mutateContent = new StringContent(
            JsonSerializer.Serialize(new { mutateOperations = operations }),
            Encoding.UTF8,
            "application/json");
        using var mutateRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://googleads.googleapis.com/v26/customers/{customerId}/googleAds:mutate")
        {
            Content = mutateContent
        };

        using var mutateResponse = await SendGoogleAdsRequestAsync(
    mutateRequest,
    accessToken,
    cancellationToken);

        if (!mutateResponse.IsSuccessStatusCode)
        {
            var errorDetail = await ReadGoogleAdsErrorDetailAsync(
                mutateResponse,
                cancellationToken);
            throw new GoogleAdsApiException(
                errorDetail,
                StatusCodes.Status502BadGateway);
        }
    }

    private async Task<CampaignForUpdate> GetCampaignForUpdateAsync(
    string customerId,
    string campaignId,
    string accessToken,
    CancellationToken cancellationToken)
    {
        var query = $"""
            SELECT
              campaign.id,
              campaign.resource_name,
              campaign_budget.resource_name,
              campaign_budget.explicitly_shared
            FROM campaign
            WHERE campaign.id = {campaignId}
            LIMIT 1
            """;
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://googleads.googleapis.com/v26/customers/{customerId}/googleAds:search")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { query }),
                Encoding.UTF8,
                "application/json")
        };

        using var response = await SendGoogleAdsRequestAsync(
    request,
    accessToken,
    cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorDetail = await ReadGoogleAdsErrorDetailAsync(
                response,
                cancellationToken);
            throw new GoogleAdsApiException(
                errorDetail,
                StatusCodes.Status502BadGateway);
        }

        CampaignBudgetSearchResponse? result;
        try
        {
            result = await response.Content
                .ReadFromJsonAsync<CampaignBudgetSearchResponse>(
                    cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new GoogleAdsApiException(
                "Google Ads API returned an invalid campaign budget response.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        var campaignResult = result?.Results?.FirstOrDefault();
        var campaignFields = campaignResult?.Campaign;
        var budgetFields = campaignResult?.CampaignBudget;
        if (campaignFields is null)
        {
            throw new GoogleAdsApiException(
                "Campaign was not found for the specified customer.",
                StatusCodes.Status404NotFound);
        }

        if (string.IsNullOrWhiteSpace(campaignFields.ResourceName) ||
            budgetFields is null ||
            string.IsNullOrWhiteSpace(budgetFields.ResourceName) ||
            budgetFields.ExplicitlyShared is null)
        {
            throw new GoogleAdsApiException(
                "Google Ads API returned incomplete campaign details.",
                StatusCodes.Status502BadGateway);
        }

        return new CampaignForUpdate(
            campaignFields.ResourceName,
            budgetFields.ResourceName,
            budgetFields.ExplicitlyShared.Value);
    }

    private async Task<HttpResponseMessage> SendGoogleAdsRequestAsync(
     HttpRequestMessage request,
     string accessToken,
     CancellationToken cancellationToken)
    {
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            return await _httpClient.SendAsync(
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
    }

    private static async Task<string> ReadGoogleAdsErrorDetailAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(
                cancellationToken);
            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken);

            if (!document.RootElement.TryGetProperty("error", out var error))
            {
                return $"Google Ads API returned HTTP {(int)response.StatusCode} without error details.";
            }

            var messages = new List<string>();
            if (error.TryGetProperty("message", out var topLevelMessage) &&
                topLevelMessage.ValueKind == JsonValueKind.String)
            {
                var message = topLevelMessage.GetString();
                if (!string.IsNullOrWhiteSpace(message))
                {
                    messages.Add(message);
                }
            }

            if (error.TryGetProperty("details", out var details) &&
                details.ValueKind == JsonValueKind.Array)
            {
                foreach (var detail in details.EnumerateArray())
                {
                    if (!detail.TryGetProperty("errors", out var errors) ||
                        errors.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var item in errors.EnumerateArray())
                    {
                        if (item.TryGetProperty("message", out var itemMessage) &&
                            itemMessage.ValueKind == JsonValueKind.String)
                        {
                            var message = itemMessage.GetString();
                            if (!string.IsNullOrWhiteSpace(message) &&
                                !messages.Contains(message, StringComparer.Ordinal))
                            {
                                messages.Add(message);
                            }
                        }

                        if (!item.TryGetProperty("errorCode", out var errorCode) ||
                            errorCode.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        foreach (var code in errorCode.EnumerateObject())
                        {
                            if (code.Value.ValueKind == JsonValueKind.String)
                            {
                                var codeValue = code.Value.GetString();
                                if (!string.IsNullOrWhiteSpace(codeValue))
                                {
                                    messages.Add($"{code.Name}: {codeValue}");
                                }
                            }
                            else if (code.Value.ValueKind == JsonValueKind.Object)
                            {
                                foreach (var nestedCode in code.Value.EnumerateObject())
                                {
                                    if (nestedCode.Value.ValueKind == JsonValueKind.String &&
                                        !string.IsNullOrWhiteSpace(nestedCode.Value.GetString()))
                                    {
                                        messages.Add(
                                            $"{code.Name}.{nestedCode.Name}: {nestedCode.Value.GetString()}");
                                    }
                                }
                            }
                        }
                    }
                }
            }

            var uniqueMessages = messages
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            return uniqueMessages.Length == 0
                ? $"Google Ads API returned HTTP {(int)response.StatusCode} without a readable error message."
                : $"Google Ads API returned HTTP {(int)response.StatusCode}: {string.Join(" | ", uniqueMessages)}";
        }
        catch (JsonException)
        {
            return $"Google Ads API returned HTTP {(int)response.StatusCode} with an unreadable error response.";
        }
    }

    private static GoogleAdsCampaignResponse MapCampaign(
        SearchCampaignResult result)
    {
        var campaign = result.Campaign;
        if (string.IsNullOrWhiteSpace(campaign?.Id) ||
            string.IsNullOrWhiteSpace(campaign.Name) ||
            string.IsNullOrWhiteSpace(campaign.Status) ||
            string.IsNullOrWhiteSpace(campaign.AdvertisingChannelType) ||
            !long.TryParse(
                result.CampaignBudget?.AmountMicros,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var budgetMicros))
        {
            throw new GoogleAdsApiException(
                "Google Ads API returned a campaign with missing or invalid fields.",
                StatusCodes.Status502BadGateway);
        }

        return new GoogleAdsCampaignResponse(
            campaign.Id,
            campaign.Name,
            campaign.Status,
            campaign.AdvertisingChannelType,
            budgetMicros);
    }

    private async Task<string> GetAccessTokenAsync(
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken)
    {
        var connection = await _db.GoogleAdsConnections
            .SingleOrDefaultAsync(
                item => item.Id == ConnectionId,
                cancellationToken);
        if (connection is null)
        {
            throw new GoogleAdsApiException(
                "Connect a Google Ads account before requesting Google Ads data.",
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

        return await RefreshAccessTokenAsync(
            clientId,
            clientSecret,
            refreshToken,
            cancellationToken);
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

    private sealed record SearchCampaignsResponse(
        [property: JsonPropertyName("results")]
        IReadOnlyList<SearchCampaignResult>? Results);

    private sealed record SearchCampaignResult(
        [property: JsonPropertyName("campaign")]
        CampaignFields? Campaign,
        [property: JsonPropertyName("campaignBudget")]
        CampaignBudgetFields? CampaignBudget);

    private sealed record CampaignFields(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("advertisingChannelType")]
        string? AdvertisingChannelType);

    private sealed record CampaignBudgetFields(
        [property: JsonPropertyName("amountMicros")] string? AmountMicros);

    private sealed record CampaignBudgetSearchResponse(
        [property: JsonPropertyName("results")]
        IReadOnlyList<CampaignBudgetSearchResult>? Results);

    private sealed record CampaignBudgetSearchResult(
        [property: JsonPropertyName("campaign")]
        CampaignResourceName? Campaign,
        [property: JsonPropertyName("campaignBudget")]
        CampaignBudgetDetails? CampaignBudget);

    private sealed record CampaignResourceName(
        [property: JsonPropertyName("resourceName")] string? ResourceName);

    private sealed record CampaignBudgetDetails(
        [property: JsonPropertyName("resourceName")] string? ResourceName,
        [property: JsonPropertyName("explicitlyShared")] bool? ExplicitlyShared);

    private sealed record CampaignForUpdate(
        string CampaignResourceName,
        string BudgetResourceName,
        bool ExplicitlyShared);
}
