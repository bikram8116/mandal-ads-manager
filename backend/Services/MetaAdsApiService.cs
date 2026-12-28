using System.Globalization;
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
    private const decimal RoasAverageFloorScale = 10_000m;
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
            "CREDIT",
            "FINANCIAL_PRODUCTS_SERVICES",
            "ISSUES_ELECTIONS_POLITICS",
            "ONLINE_GAMBLING_AND_GAMING",
            "NONE"
        };
    private static readonly HashSet<string> SupportedBuyingTypes =
        new(StringComparer.Ordinal)
        {
            "AUCTION",
            "RESERVED"
        };
    private static readonly HashSet<string> SupportedBidStrategies =
        new(StringComparer.Ordinal)
        {
            "LOWEST_COST_WITHOUT_CAP",
            "LOWEST_COST_WITH_BID_CAP",
            "COST_CAP",
            "LOWEST_COST_WITH_MIN_ROAS"
        };
    private static readonly HashSet<string> SupportedBillingEvents =
        new(StringComparer.Ordinal)
        {
            "APP_INSTALLS",
            "IMPRESSIONS",
            "LINK_CLICKS",
            "OFFER_CLAIMS",
            "PAGE_LIKES",
            "POST_ENGAGEMENT",
            "THRUPLAY"
        };
    private static readonly HashSet<string> SupportedOptimizationGoals =
        new(StringComparer.Ordinal)
        {
            "AD_RECALL_LIFT",
            "APP_INSTALLS",
            "CONVERSATIONS",
            "ENGAGED_USERS",
            "EVENT_RESPONSES",
            "IMPRESSIONS",
            "LANDING_PAGE_VIEWS",
            "LEAD_GENERATION",
            "LINK_CLICKS",
            "OFFSITE_CONVERSIONS",
            "PAGE_LIKES",
            "POST_ENGAGEMENT",
            "REACH",
            "THRUPLAY",
            "VALUE",
            "ADVERTISER_SILOED_VALUE",
            "VISIT_INSTAGRAM_PROFILE"
        };
    private static readonly IReadOnlyDictionary<string, HashSet<string>>
        OptimizationGoalsByObjective =
            new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
            {
                ["OUTCOME_AWARENESS"] =
                [
                    "AD_RECALL_LIFT",
                    "IMPRESSIONS",
                    "REACH",
                    "THRUPLAY"
                ],
                ["OUTCOME_TRAFFIC"] =
                [
                    "IMPRESSIONS",
                    "LANDING_PAGE_VIEWS",
                    "LINK_CLICKS",
                    "REACH",
                    "VISIT_INSTAGRAM_PROFILE"
                ],
                ["OUTCOME_ENGAGEMENT"] =
                [
                    "CONVERSATIONS",
                    "ENGAGED_USERS",
                    "EVENT_RESPONSES",
                    "PAGE_LIKES",
                    "POST_ENGAGEMENT",
                    "THRUPLAY"
                ],
                ["OUTCOME_LEADS"] =
                [
                    "CONVERSATIONS",
                    "LEAD_GENERATION",
                    "OFFSITE_CONVERSIONS"
                ],
                ["OUTCOME_APP_PROMOTION"] =
                [
                    "APP_INSTALLS",
                    "OFFSITE_CONVERSIONS"
                ],
                ["OUTCOME_SALES"] =
                [
                    "ADVERTISER_SILOED_VALUE",
                    "OFFSITE_CONVERSIONS",
                    "VALUE"
                ]
            };
    private static readonly HashSet<string> ReservedOptimizationGoals =
        new(StringComparer.Ordinal)
        {
            "AD_RECALL_LIFT",
            "IMPRESSIONS",
            "REACH"
        };
    private static readonly IReadOnlyDictionary<string, HashSet<string>>
        BillingEventsByOptimizationGoal =
            new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
            {
                ["AD_RECALL_LIFT"] = ["IMPRESSIONS"],
                ["APP_INSTALLS"] = ["APP_INSTALLS"],
                ["CONVERSATIONS"] = ["IMPRESSIONS"],
                ["ENGAGED_USERS"] = ["IMPRESSIONS"],
                ["EVENT_RESPONSES"] = ["IMPRESSIONS"],
                ["IMPRESSIONS"] = ["IMPRESSIONS"],
                ["LANDING_PAGE_VIEWS"] = ["IMPRESSIONS"],
                ["LEAD_GENERATION"] = ["IMPRESSIONS"],
                ["LINK_CLICKS"] = ["LINK_CLICKS"],
                ["OFFSITE_CONVERSIONS"] = ["IMPRESSIONS"],
                ["PAGE_LIKES"] = ["PAGE_LIKES"],
                ["POST_ENGAGEMENT"] = ["POST_ENGAGEMENT"],
                ["REACH"] = ["IMPRESSIONS"],
                ["THRUPLAY"] = ["THRUPLAY"],
                ["VALUE"] = ["IMPRESSIONS"],
                ["ADVERTISER_SILOED_VALUE"] = ["IMPRESSIONS"],
                ["VISIT_INSTAGRAM_PROFILE"] = ["IMPRESSIONS"]
            };
    private static readonly HashSet<string> SupportedPlacements =
        new(StringComparer.Ordinal)
        {
            "facebook",
            "instagram",
            "audience_network",
            "messenger"
        };
    private static readonly HashSet<string> SupportedCallToActionTypes =
        new(StringComparer.Ordinal)
        {
            "APPLY_NOW",
            "BOOK_TRAVEL",
            "CALL_NOW",
            "CONTACT_US",
            "DOWNLOAD",
            "GET_DIRECTIONS",
            "GET_OFFER",
            "GET_QUOTE",
            "LEARN_MORE",
            "ORDER_NOW",
            "PLAY_GAME",
            "SHOP_NOW",
            "SIGN_UP",
            "SUBSCRIBE",
            "WATCH_MORE"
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
                ["fields"] =
                    "id,name,objective,status,effective_status,created_time,buying_type,bid_strategy,daily_budget,lifetime_budget,spend_cap,start_time,stop_time,special_ad_category_country,is_adset_budget_sharing_enabled,special_ad_categories,adsets.limit(100){id,name,status,effective_status,daily_budget,lifetime_budget,billing_event,optimization_goal,bid_strategy,bid_amount,start_time,end_time,targeting,ads.limit(100){id,name,status,effective_status,creative{id,name,object_story_spec}}}",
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

                campaigns.Add(MapMetaCampaign(campaign));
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

    private static MetaAdsCampaignResponse MapMetaCampaign(MetaCampaign campaign)
    {
        var adSets = campaign.AdSets?.Data?
            .Where(adSet => !string.IsNullOrWhiteSpace(adSet.Id))
            .Select(adSet => new MetaAdsAdSetResponse(
                adSet.Id!,
                adSet.Name,
                adSet.EffectiveStatus ?? adSet.Status,
                adSet.DailyBudget,
                adSet.LifetimeBudget,
                adSet.BillingEvent,
                adSet.OptimizationGoal,
                adSet.BidStrategy,
                adSet.BidAmount,
                adSet.StartTime,
                adSet.EndTime,
                MapMetaTargeting(adSet.Targeting),
                adSet.Ads?.Data?
                    .Where(ad => !string.IsNullOrWhiteSpace(ad.Id))
                    .Select(ad => new MetaAdsAdResponse(
                        ad.Id!,
                        ad.Name,
                        ad.EffectiveStatus ?? ad.Status,
                        MapMetaCreative(ad.Creative)))
                    .ToArray()))
            .ToArray();

        return new MetaAdsCampaignResponse(
            campaign.Id!,
            campaign.Name,
            campaign.Objective,
            campaign.Status,
            campaign.EffectiveStatus,
            campaign.CreatedTime,
            campaign.BuyingType,
            campaign.BidStrategy,
            campaign.DailyBudget,
            campaign.LifetimeBudget,
            campaign.SpendCap,
            campaign.StartTime,
            campaign.StopTime,
            campaign.SpecialAdCategoryCountry,
            campaign.IsAdSetBudgetSharingEnabled,
            campaign.SpecialAdCategories,
            adSets);
    }

    private static MetaAdsTargetingResponse? MapMetaTargeting(
        MetaTargeting? targeting)
    {
        if (targeting is null)
        {
            return null;
        }

        var locations = targeting.GeoLocations?.Countries;
        var interests = targeting.FlexibleSpec?
            .SelectMany(spec => spec.Interests ?? [])
            .Where(interest => !string.IsNullOrWhiteSpace(interest.Id))
            .Select(interest => string.IsNullOrWhiteSpace(interest.Name)
                ? interest.Id!
                : $"{interest.Name} ({interest.Id})")
            .ToArray();

        return new MetaAdsTargetingResponse(
            targeting.AgeMin,
            targeting.AgeMax,
            targeting.Genders,
            locations,
            interests,
            targeting.PublisherPlatforms);
    }

    private static MetaAdsCreativeResponse? MapMetaCreative(
        MetaAdCreative? creative)
    {
        if (creative is null)
        {
            return null;
        }

        var linkData = creative.ObjectStorySpec?.LinkData;
        return new MetaAdsCreativeResponse(
            creative.Id,
            creative.Name,
            creative.ObjectStorySpec?.PageId,
            linkData?.Message,
            linkData?.Name,
            linkData?.Description,
            linkData?.Picture,
            linkData?.Link,
            linkData?.CallToAction?.Type);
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

    public async Task<MetaAdsCampaignCreationResponse> CreateCampaignAsync(
        CreateMetaAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var graphAccountId = NormalizeAccountId(request.AccountId);
        var validatedRequest = ValidateCreateCampaignRequest(request);
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var graphApiVersion = GetGraphApiVersion();
        var accountEndpoint =
            $"https://graph.facebook.com/{graphApiVersion}/{graphAccountId}";

        var campaignParameters = new Dictionary<string, string>
        {
            ["name"] = validatedRequest.Name,
            ["objective"] = validatedRequest.Objective,
            ["status"] = "PAUSED",
            ["special_ad_categories"] =
                JsonSerializer.Serialize(validatedRequest.SpecialAdCategories)
        };

        if (validatedRequest.BuyingType is not "RESERVED")
        {
            campaignParameters["is_adset_budget_sharing_enabled"] =
                validatedRequest.IsAdsetBudgetSharingEnabled ? "1" : "0";
        }

        if (validatedRequest.SpecialAdCategoryCountry is not null)
        {
            campaignParameters["special_ad_category_country"] =
                JsonSerializer.Serialize(validatedRequest.SpecialAdCategoryCountry);
        }

        if (validatedRequest.BuyingType is not null)
        {
            campaignParameters["buying_type"] = validatedRequest.BuyingType;
        }

        if (validatedRequest.SpendCap is not null)
        {
            campaignParameters["spend_cap"] =
                validatedRequest.SpendCap.Value.ToString(CultureInfo.InvariantCulture);
        }

        if (validatedRequest.IsSkadnetworkAttribution is not null)
        {
            campaignParameters["is_skadnetwork_attribution"] =
                validatedRequest.IsSkadnetworkAttribution.Value ? "true" : "false";
        }

        if (validatedRequest.PromotedObject is not null)
        {
            campaignParameters["promoted_object"] =
                JsonSerializer.Serialize(validatedRequest.PromotedObject.Value);
        }

        var campaignId = await CreateMetaObjectAsync(
            $"{accountEndpoint}/campaigns",
            campaignParameters,
            accessToken,
            "Meta rejected the campaign creation request.",
            cancellationToken);

        var adSetParameters = new Dictionary<string, string>
        {
            ["name"] = validatedRequest.AdSet.Name,
            ["campaign_id"] = campaignId,
            ["daily_budget"] =
                validatedRequest.AdSet.DailyBudget.ToString(CultureInfo.InvariantCulture),
            ["billing_event"] = validatedRequest.AdSet.BillingEvent,
            ["optimization_goal"] = validatedRequest.AdSet.OptimizationGoal,
            ["start_time"] = FormatMetaDateTime(validatedRequest.AdSet.StartTime),
            ["targeting"] = SerializeMetaTargeting(validatedRequest.AdSet.Targeting),
            ["status"] = "PAUSED"
        };

        if (validatedRequest.AdSet.StopTime is not null)
        {
            adSetParameters["end_time"] =
                FormatMetaDateTime(validatedRequest.AdSet.StopTime.Value);
        }

        if (validatedRequest.AdSet.BidStrategy is not null)
        {
            adSetParameters["bid_strategy"] =
                validatedRequest.AdSet.BidStrategy;
        }

        if (validatedRequest.AdSet.BidAmount is not null)
        {
            adSetParameters["bid_amount"] =
                validatedRequest.AdSet.BidAmount.Value.ToString(
                    CultureInfo.InvariantCulture);
        }

        if (validatedRequest.AdSet.RoasAverageFloor is not null)
        {
            adSetParameters["bid_constraints"] = JsonSerializer.Serialize(
                new
                {
                    roas_average_floor =
                        validatedRequest.AdSet.RoasAverageFloor.Value
                });
        }

        var adSetId = await CreateWithPartialFailureContextAsync(
            () => CreateMetaObjectAsync(
                $"{accountEndpoint}/adsets",
                adSetParameters,
                accessToken,
                "Meta rejected the ad set creation request.",
                cancellationToken),
            $"Campaign {campaignId} was created, but ad set creation failed.");

        var linkData = new Dictionary<string, object?>
        {
            ["message"] = validatedRequest.Creative.Message,
            ["name"] = validatedRequest.Creative.Title,
            ["picture"] = validatedRequest.Creative.ImageUrl,
            ["link"] = validatedRequest.Creative.Link,
            ["call_to_action"] = new
            {
                type = validatedRequest.Creative.CallToActionType,
                value = new { link = validatedRequest.Creative.Link }
            }
        };
        if (validatedRequest.Creative.Description is not null)
        {
            linkData["description"] = validatedRequest.Creative.Description;
        }

        var creativeParameters = new Dictionary<string, string>
        {
            ["name"] = validatedRequest.Creative.Title,
            ["object_story_spec"] = JsonSerializer.Serialize(new
            {
                page_id = validatedRequest.Creative.PageId,
                link_data = linkData
            })
        };
        var adCreativeEndpoint = $"{accountEndpoint}/adcreatives";
        var creativeId = await CreateWithPartialFailureContextAsync(
            () => CreateMetaObjectAsync(
                adCreativeEndpoint,
                creativeParameters,
                accessToken,
                "Meta rejected the creative creation request.",
                cancellationToken),
            $"Campaign {campaignId} and ad set {adSetId} were created, but creative creation failed.");

        var adParameters = new Dictionary<string, string>
        {
            ["name"] = validatedRequest.Name,
            ["adset_id"] = adSetId,
            ["creative"] = JsonSerializer.Serialize(new { creative_id = creativeId }),
            ["status"] = "PAUSED"
        };
        var adId = await CreateWithPartialFailureContextAsync(
            () => CreateMetaObjectAsync(
                $"{accountEndpoint}/ads",
                adParameters,
                accessToken,
                "Meta rejected the ad creation request.",
                cancellationToken),
            $"Campaign {campaignId}, ad set {adSetId}, and creative {creativeId} were created, but ad creation failed.");

        return new MetaAdsCampaignCreationResponse(
            campaignId,
            validatedRequest.Name,
            adSetId,
            creativeId,
            adId,
            "PAUSED");
    }

    private async Task<string> CreateMetaObjectAsync(
        string endpoint,
        Dictionary<string, string> parameters,
        string accessToken,
        string failureMessage,
        CancellationToken cancellationToken)
    {
        using var requestContent = new FormUrlEncodedContent(parameters);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = requestContent
        };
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
                failureMessage,
                cancellationToken);
        }

        MetaObjectCreateResult? result;
        try
        {
            result = await response.Content
                .ReadFromJsonAsync<MetaObjectCreateResult>(
                    cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new MetaAdsApiException(
                "Meta returned an invalid object creation response.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        if (string.IsNullOrWhiteSpace(result?.Id))
        {
            throw new MetaAdsApiException(
                "Meta's object creation response did not contain an ID.",
                StatusCodes.Status502BadGateway);
        }

        return result.Id;
    }

    private static async Task<string> CreateWithPartialFailureContextAsync(
        Func<Task<string>> create,
        string failureContext)
    {
        try
        {
            return await create();
        }
        catch (MetaAdsApiException exception)
        {
            throw new MetaAdsApiException(
                $"{failureContext} {exception.Message}",
                exception.StatusCode,
                exception);
        }
    }


    private static string SerializeMetaTargeting(
        ValidatedMetaTargeting targeting)
    {
        var metaTargeting = new Dictionary<string, object>
        {
            ["age_min"] = targeting.AgeMin,
            ["age_max"] = targeting.AgeMax,
            ["geo_locations"] = new { countries = targeting.Locations },
            ["publisher_platforms"] = targeting.Placements,

            // Explicitly disable Advantage Audience
            ["targeting_automation"] = new
            {
                advantage_audience = 0
            }
        };

        if (targeting.Genders.Count > 0)
        {
            metaTargeting["genders"] = targeting.Genders;
        }

        if (targeting.Interests.Count > 0)
        {
            metaTargeting["flexible_spec"] = new[]
            {
            new
            {
                interests = targeting.Interests
                    .Select(id => new { id })
                    .ToArray()
            }
        };
        }

        return JsonSerializer.Serialize(metaTargeting);
    }


    private static string FormatMetaDateTime(DateTimeOffset value)
    {
        var formattedValue = value.ToString(
            "yyyy-MM-dd'T'HH:mm:sszzz",
            CultureInfo.InvariantCulture);
        return formattedValue.Remove(formattedValue.Length - 3, 1);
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

    public async Task DeleteCampaignAsync(
        string campaignId,
        CancellationToken cancellationToken)
    {
        var normalizedCampaignId = NormalizeCampaignId(campaignId);
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var graphApiVersion = GetGraphApiVersion();
        var endpoint =
            $"https://graph.facebook.com/{graphApiVersion}/{normalizedCampaignId}";
        using var httpRequest = new HttpRequestMessage(HttpMethod.Delete, endpoint);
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
                "Meta rejected the campaign deletion request.",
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
                "Meta returned an invalid campaign deletion response.",
                StatusCodes.Status502BadGateway,
                exception);
        }

        if (result?.Success is not true)
        {
            throw new MetaAdsApiException(
                "Meta did not confirm that the campaign was deleted.",
                StatusCodes.Status502BadGateway);
        }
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
        if (request.AdSet is null || request.Creative is null)
        {
            throw new MetaAdsApiException(
                "Provide both adSet and creative details.",
                StatusCodes.Status400BadRequest);
        }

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
                    "Special ad categories must be unique supported values: HOUSING, EMPLOYMENT, CREDIT, FINANCIAL_PRODUCTS_SERVICES, ISSUES_ELECTIONS_POLITICS, ONLINE_GAMBLING_AND_GAMING, or NONE.",
                    StatusCodes.Status400BadRequest);
            }

            categories.Add(normalizedCategory);
        }

        if (categories.Contains("NONE", StringComparer.Ordinal) && categories.Count > 1)
        {
            throw new MetaAdsApiException(
                "NONE cannot be combined with another special ad category.",
                StatusCodes.Status400BadRequest);
        }

        var categoryCountries = ValidateCountryCodes(
            request.SpecialAdCategoryCountry,
            "specialAdCategoryCountry");
        var buyingType = NormalizeCampaignOption(
            request.BuyingType,
            SupportedBuyingTypes,
            "Buying type must be AUCTION or RESERVED.");
        var bidStrategy = NormalizeCampaignOption(
            request.BidStrategy,
            SupportedBidStrategies,
            "Choose a supported Meta campaign bid strategy.");

        if (buyingType is "RESERVED" && request.IsAdsetBudgetSharingEnabled)
        {
            throw new MetaAdsApiException(
                "Ad set budget sharing is not available for RESERVED buying type campaigns.",
                StatusCodes.Status400BadRequest);
        }

        if (request.SpendCap is <= 0)
        {
            throw new MetaAdsApiException(
                "Campaign spendCap must be greater than zero in the ad account's currency subunits.",
                StatusCodes.Status400BadRequest);
        }

        if (request.PromotedObject is { ValueKind: not JsonValueKind.Object })
        {
            throw new MetaAdsApiException(
                "promotedObject must be a JSON object.",
                StatusCodes.Status400BadRequest);
        }

        var adSet = ValidateCreateAdSetRequest(
            request.AdSet,
            buyingType,
            bidStrategy,
            objective);
        var creative = ValidateCreateCreativeRequest(request.Creative);

        return new ValidatedMetaCampaignRequest(
            name,
            objective,
            status,
            categories,
            categoryCountries,
            buyingType,
            request.SpendCap,
            request.IsAdsetBudgetSharingEnabled,
            request.IsSkadnetworkAttribution,
            request.PromotedObject,
            adSet,
            creative);
    }

    private static ValidatedMetaAdSet ValidateCreateAdSetRequest(
        CreateMetaAdsAdSetRequest request,
        string? buyingType,
        string? campaignBidStrategy,
        string campaignObjective)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255)
        {
            throw new MetaAdsApiException(
                "Ad set name must contain between 1 and 255 characters.",
                StatusCodes.Status400BadRequest);
        }

        if (request.DailyBudget <= 0)
        {
            throw new MetaAdsApiException(
                "Ad set dailyBudget must be greater than zero in the ad account's currency subunits.",
                StatusCodes.Status400BadRequest);
        }

        var billingEvent = NormalizeCampaignOption(
            request.BillingEvent,
            SupportedBillingEvents,
            "Choose a supported Meta ad set billingEvent.");
        var optimizationGoal = NormalizeCampaignOption(
            request.OptimizationGoal,
            SupportedOptimizationGoals,
            "Choose a supported Meta ad set optimizationGoal.");
        if (billingEvent is null || optimizationGoal is null)
        {
            throw new MetaAdsApiException(
                "Provide both billingEvent and optimizationGoal for the ad set.",
                StatusCodes.Status400BadRequest);
        }

        if (!OptimizationGoalsByObjective.TryGetValue(
                campaignObjective,
                out var compatibleOptimizationGoals) ||
            !compatibleOptimizationGoals.Contains(optimizationGoal))
        {
            throw new MetaAdsApiException(
                $"Optimization goal {optimizationGoal} is not compatible with campaign objective {campaignObjective}. Choose a compatible goal before creating the campaign.",
                StatusCodes.Status400BadRequest);
        }

        if (buyingType == "RESERVED" &&
            (campaignObjective != "OUTCOME_AWARENESS" ||
             !ReservedOptimizationGoals.Contains(optimizationGoal)))
        {
            throw new MetaAdsApiException(
                "RESERVED buying type supports only OUTCOME_AWARENESS campaigns with AD_RECALL_LIFT, IMPRESSIONS, or REACH optimization goals.",
                StatusCodes.Status400BadRequest);
        }

        if (!BillingEventsByOptimizationGoal.TryGetValue(
                optimizationGoal,
                out var compatibleBillingEvents) ||
            !compatibleBillingEvents.Contains(billingEvent))
        {
            throw new MetaAdsApiException(
                $"Billing event {billingEvent} is not compatible with optimization goal {optimizationGoal}.",
                StatusCodes.Status400BadRequest);
        }

        var adSetBidStrategy = NormalizeCampaignOption(
            request.BidStrategy,
            SupportedBidStrategies,
            "Choose a supported Meta ad set bidStrategy.");
        if (campaignBidStrategy is not null &&
            adSetBidStrategy is not null)
        {
            throw new MetaAdsApiException(
                "Provide bidStrategy either at the campaign level or the ad set level, not both.",
                StatusCodes.Status400BadRequest);
        }

        var bidStrategy = adSetBidStrategy
     ?? campaignBidStrategy
     ?? (buyingType == "AUCTION"
         ? "LOWEST_COST_WITHOUT_CAP"
         : null);
        long? scaledRoasAverageFloor = null;
        if (request.BidAmount is <= 0)
        {
            throw new MetaAdsApiException(
                "Ad set bidAmount must be greater than zero.",
                StatusCodes.Status400BadRequest);
        }

        if (request.RoasAverageFloor is <= 0)
        {
            throw new MetaAdsApiException(
                "Ad set roasAverageFloor must be greater than zero.",
                StatusCodes.Status400BadRequest);
        }

        if ((bidStrategy is "LOWEST_COST_WITH_BID_CAP" or "COST_CAP") &&
            request.BidAmount is null)
        {
            throw new MetaAdsApiException(
                "Provide adSet.bidAmount when using a bid-cap or cost-cap strategy.",
                StatusCodes.Status400BadRequest);
        }

        if ((optimizationGoal == "REACH" || buyingType == "RESERVED") &&
            request.BidAmount is null)
        {
            throw new MetaAdsApiException(
                "Provide adSet.bidAmount when using the REACH optimization goal or RESERVED buying type.",
                StatusCodes.Status400BadRequest);
        }

        if (bidStrategy == "LOWEST_COST_WITHOUT_CAP" &&
            request.BidAmount is not null)
        {
            throw new MetaAdsApiException(
                "Do not provide bidAmount with the LOWEST_COST_WITHOUT_CAP strategy.",
                StatusCodes.Status400BadRequest);
        }

        if (bidStrategy == "LOWEST_COST_WITH_MIN_ROAS")
        {
            if (request.RoasAverageFloor is null)
            {
                throw new MetaAdsApiException(
                    "Provide adSet.roasAverageFloor for the LOWEST_COST_WITH_MIN_ROAS strategy.",
                    StatusCodes.Status400BadRequest);
            }

            if (optimizationGoal != "VALUE")
            {
                throw new MetaAdsApiException(
                    "LOWEST_COST_WITH_MIN_ROAS requires optimizationGoal VALUE. Advertiser siloed value may not be available for this account.",
                    StatusCodes.Status400BadRequest);
            }

            var scaledValue =
                request.RoasAverageFloor.Value * RoasAverageFloorScale;
            if (scaledValue > int.MaxValue ||
                scaledValue != decimal.Truncate(scaledValue))
            {
                throw new MetaAdsApiException(
                    "Ad set roasAverageFloor must be a positive ROAS multiplier with at most four decimal places.",
                    StatusCodes.Status400BadRequest);
            }

            scaledRoasAverageFloor = decimal.ToInt64(scaledValue);
        }
        else if (request.RoasAverageFloor is not null)
        {
            throw new MetaAdsApiException(
                "Provide roasAverageFloor only with LOWEST_COST_WITH_MIN_ROAS.",
                StatusCodes.Status400BadRequest);
        }

        if (request.StartTime == default)
        {
            throw new MetaAdsApiException(
                "Provide an ad set startTime with a timezone offset.",
                StatusCodes.Status400BadRequest);
        }

        if (request.StopTime is not null &&
            request.StopTime <= request.StartTime)
        {
            throw new MetaAdsApiException(
                "Ad set stopTime must be later than startTime.",
                StatusCodes.Status400BadRequest);
        }

        if (request.Targeting is null)
        {
            throw new MetaAdsApiException(
                "Provide ad set targeting details.",
                StatusCodes.Status400BadRequest);
        }

        return new ValidatedMetaAdSet(
            name,
            request.DailyBudget,
            billingEvent,
            optimizationGoal,
            bidStrategy,
            request.BidAmount,
            scaledRoasAverageFloor,
            request.StartTime,
            request.StopTime,
            ValidateCreateTargetingRequest(request.Targeting));
    }

    private static ValidatedMetaTargeting ValidateCreateTargetingRequest(
        CreateMetaAdsTargetingRequest request)
    {
        if (request.AgeMin is < 18 or > 65 ||
            request.AgeMax is < 18 or > 65 ||
            request.AgeMin > request.AgeMax)
        {
            throw new MetaAdsApiException(
                "Targeting ageMin and ageMax must be between 18 and 65, with ageMin no greater than ageMax.",
                StatusCodes.Status400BadRequest);
        }

        var genders = request.Genders ?? [];
        if (genders.Any(gender => gender is not (1 or 2)) ||
            genders.Distinct().Count() != genders.Count)
        {
            throw new MetaAdsApiException(
                "Targeting genders may contain unique values 1 (male) and 2 (female). Leave empty to include all genders.",
                StatusCodes.Status400BadRequest);
        }

        var locations = ValidateCountryCodes(request.Locations, "targeting.locations");
        if (locations is null || locations.Count == 0)
        {
            throw new MetaAdsApiException(
                "Provide at least one targeting location as an ISO 3166-1 alpha-2 country code, such as IN for India.",
                StatusCodes.Status400BadRequest);
        }

        var interests = new List<string>();
        foreach (var interest in request.Interests ?? [])
        {
            var normalizedInterest = interest?.Trim();
            if (string.IsNullOrWhiteSpace(normalizedInterest) ||
                !normalizedInterest.All(char.IsAsciiDigit) ||
                interests.Contains(normalizedInterest, StringComparer.Ordinal))
            {
                throw new MetaAdsApiException(
                    "Targeting interests must be unique Meta interest IDs containing only digits.",
                    StatusCodes.Status400BadRequest);
            }

            interests.Add(normalizedInterest);
        }

        var placements = new List<string>();
        foreach (var placement in request.Placements ?? [])
        {
            var normalizedPlacement = placement?.Trim().ToLowerInvariant();
            if (normalizedPlacement is null ||
                !SupportedPlacements.Contains(normalizedPlacement) ||
                placements.Contains(normalizedPlacement, StringComparer.Ordinal))
            {
                throw new MetaAdsApiException(
                    "Targeting placements must be unique supported values: facebook, instagram, audience_network, or messenger.",
                    StatusCodes.Status400BadRequest);
            }

            placements.Add(normalizedPlacement);
        }

        if (placements.Count == 0)
        {
            throw new MetaAdsApiException(
                "Select at least one targeting placement.",
                StatusCodes.Status400BadRequest);
        }

        return new ValidatedMetaTargeting(
            request.AgeMin,
            request.AgeMax,
            genders,
            locations,
            interests,
            placements);
    }

    private static ValidatedMetaCreative ValidateCreateCreativeRequest(
        CreateMetaAdsCreativeRequest request)
    {
        var pageId = request.PageId?.Trim();
        if (string.IsNullOrWhiteSpace(pageId) ||
            !pageId.All(char.IsAsciiDigit))
        {
            throw new MetaAdsApiException(
                "Creative pageId must contain only digits.",
                StatusCodes.Status400BadRequest);
        }

        var message = request.Message?.Trim();
        var title = request.Title?.Trim();
        if (string.IsNullOrWhiteSpace(message) || message.Length > 5000)
        {
            throw new MetaAdsApiException(
                "Creative message must contain between 1 and 5000 characters.",
                StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(title) || title.Length > 255)
        {
            throw new MetaAdsApiException(
                "Creative title must contain between 1 and 255 characters.",
                StatusCodes.Status400BadRequest);
        }

        var imageUrl = NormalizeWebUrl(request.ImageUrl, "imageUrl", requireHttps: true);
        var link = NormalizeWebUrl(request.Link, "link", requireHttps: false);
        var callToActionType = NormalizeCampaignOption(
            request.CallToActionType,
            SupportedCallToActionTypes,
            "Choose a supported Meta creative callToActionType.");
        if (callToActionType is null)
        {
            throw new MetaAdsApiException(
                "Provide a creative callToActionType.",
                StatusCodes.Status400BadRequest);
        }

        var description = request.Description?.Trim();
        return new ValidatedMetaCreative(
            pageId,
            message,
            title,
            string.IsNullOrWhiteSpace(description) ? null : description,
            imageUrl,
            link,
            callToActionType);
    }

    private static string NormalizeWebUrl(
        string? value,
        string fieldName,
        bool requireHttps)
    {
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps &&
             (requireHttps || uri.Scheme != Uri.UriSchemeHttp)))
        {
            var schemeRequirement = requireHttps ? "HTTPS" : "HTTP or HTTPS";
            throw new MetaAdsApiException(
                $"Creative {fieldName} must be an absolute {schemeRequirement} URL.",
                StatusCodes.Status400BadRequest);
        }

        return uri.AbsoluteUri;
    }

    private static IReadOnlyList<string>? ValidateCountryCodes(
        IReadOnlyList<string>? countries,
        string fieldName)
    {
        if (countries is null)
        {
            return null;
        }

        var normalizedCountries = new List<string>(countries.Count);
        foreach (var country in countries)
        {
            var normalizedCountry = country?.Trim().ToUpperInvariant();
            if (normalizedCountry is null ||
                normalizedCountry.Length != 2 ||
                !normalizedCountry.All(character =>
                    character is >= 'A' and <= 'Z') ||
                normalizedCountries.Contains(normalizedCountry, StringComparer.Ordinal))
            {
                throw new MetaAdsApiException(
                    $"{fieldName} must contain unique two-letter country codes.",
                    StatusCodes.Status400BadRequest);
            }

            normalizedCountries.Add(normalizedCountry);
        }

        return normalizedCountries;
    }

    private static string? NormalizeCampaignOption(
        string? value,
        HashSet<string> supportedValues,
        string errorMessage)
    {
        if (value is null)
        {
            return null;
        }

        var normalizedValue = value.Trim().ToUpperInvariant();
        if (!supportedValues.Contains(normalizedValue))
        {
            throw new MetaAdsApiException(
                errorMessage,
                StatusCodes.Status400BadRequest);
        }

        return normalizedValue;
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
        IReadOnlyList<string> SpecialAdCategories,
        IReadOnlyList<string>? SpecialAdCategoryCountry,
        string? BuyingType,
        long? SpendCap,
        bool IsAdsetBudgetSharingEnabled,
        bool? IsSkadnetworkAttribution,
        JsonElement? PromotedObject,
        ValidatedMetaAdSet AdSet,
        ValidatedMetaCreative Creative);

    private sealed record ValidatedMetaAdSet(
        string Name,
        long DailyBudget,
        string BillingEvent,
        string OptimizationGoal,
        string? BidStrategy,
        long? BidAmount,
        long? RoasAverageFloor,
        DateTimeOffset StartTime,
        DateTimeOffset? StopTime,
        ValidatedMetaTargeting Targeting);

    private sealed record ValidatedMetaTargeting(
        int AgeMin,
        int AgeMax,
        IReadOnlyList<int> Genders,
        IReadOnlyList<string> Locations,
        IReadOnlyList<string> Interests,
        IReadOnlyList<string> Placements);

    private sealed record ValidatedMetaCreative(
        string PageId,
        string Message,
        string Title,
        string? Description,
        string ImageUrl,
        string Link,
        string CallToActionType);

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
        [property: JsonPropertyName("created_time")] string? CreatedTime,
        [property: JsonPropertyName("buying_type")] string? BuyingType,
        [property: JsonPropertyName("bid_strategy")] string? BidStrategy,
        [property: JsonPropertyName("daily_budget")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? DailyBudget,
        [property: JsonPropertyName("lifetime_budget")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? LifetimeBudget,
        [property: JsonPropertyName("spend_cap")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? SpendCap,
        [property: JsonPropertyName("start_time")] string? StartTime,
        [property: JsonPropertyName("stop_time")] string? StopTime,
        [property: JsonPropertyName("special_ad_category_country")]
        List<string>? SpecialAdCategoryCountry,
        [property: JsonPropertyName("is_adset_budget_sharing_enabled")]
        bool? IsAdSetBudgetSharingEnabled,
        [property: JsonPropertyName("special_ad_categories")]
        List<string>? SpecialAdCategories,
        [property: JsonPropertyName("adsets")] MetaAdSetPage? AdSets);

    private sealed record MetaAdSetPage(
        [property: JsonPropertyName("data")] List<MetaAdSet>? Data);

    private sealed record MetaAdSet(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("effective_status")] string? EffectiveStatus,
        [property: JsonPropertyName("daily_budget")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? DailyBudget,
        [property: JsonPropertyName("lifetime_budget")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? LifetimeBudget,
        [property: JsonPropertyName("billing_event")] string? BillingEvent,
        [property: JsonPropertyName("optimization_goal")] string? OptimizationGoal,
        [property: JsonPropertyName("bid_strategy")] string? BidStrategy,
        [property: JsonPropertyName("bid_amount")]
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        long? BidAmount,
        [property: JsonPropertyName("start_time")] string? StartTime,
        [property: JsonPropertyName("end_time")] string? EndTime,
        [property: JsonPropertyName("targeting")] MetaTargeting? Targeting,
        [property: JsonPropertyName("ads")] MetaAdPage? Ads);

    private sealed record MetaTargeting(
        [property: JsonPropertyName("age_min")] int? AgeMin,
        [property: JsonPropertyName("age_max")] int? AgeMax,
        [property: JsonPropertyName("genders")] List<int>? Genders,
        [property: JsonPropertyName("geo_locations")] MetaGeoLocations? GeoLocations,
        [property: JsonPropertyName("publisher_platforms")]
        List<string>? PublisherPlatforms,
        [property: JsonPropertyName("flexible_spec")]
        List<MetaFlexibleSpec>? FlexibleSpec);

    private sealed record MetaGeoLocations(
        [property: JsonPropertyName("countries")] List<string>? Countries);

    private sealed record MetaFlexibleSpec(
        [property: JsonPropertyName("interests")] List<MetaInterest>? Interests);

    private sealed record MetaInterest(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name);

    private sealed record MetaAdPage(
        [property: JsonPropertyName("data")] List<MetaAd>? Data);

    private sealed record MetaAd(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("effective_status")] string? EffectiveStatus,
        [property: JsonPropertyName("creative")] MetaAdCreative? Creative);

    private sealed record MetaAdCreative(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("object_story_spec")]
        MetaObjectStorySpec? ObjectStorySpec);

    private sealed record MetaObjectStorySpec(
        [property: JsonPropertyName("page_id")] string? PageId,
        [property: JsonPropertyName("link_data")] MetaLinkData? LinkData);

    private sealed record MetaLinkData(
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("description")] string? Description,
        [property: JsonPropertyName("picture")] string? Picture,
        [property: JsonPropertyName("link")] string? Link,
        [property: JsonPropertyName("call_to_action")]
        MetaCallToAction? CallToAction);

    private sealed record MetaCallToAction(
        [property: JsonPropertyName("type")] string? Type);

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

    private sealed record MetaObjectCreateResult(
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
