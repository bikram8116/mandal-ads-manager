using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MandalAds.Api.DTOs;
using MandalAds.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MandalAds.Api.Controllers;

[ApiController]
[Route("api/linkedin-ads")]
public sealed partial class LinkedInAdsController : ControllerBase
{
    private const string StateCookieName = "linkedin-ads-oauth-state";
    private static readonly HashSet<string> SupportedObjectives =
        new(StringComparer.Ordinal)
        {
            "BRAND_AWARENESS",
            "ENGAGEMENT",
            "JOB_APPLICANTS",
            "LEAD_GENERATION",
            "WEBSITE_CONVERSIONS",
            "WEBSITE_VISITS",
            "VIDEO_VIEWS"
        };

    private readonly IConfiguration _configuration;
    private readonly ILinkedInAdsOAuthService _oauthService;
    private readonly ILinkedInAdsApiService _apiService;

    public LinkedInAdsController(
        IConfiguration configuration,
        ILinkedInAdsOAuthService oauthService,
        ILinkedInAdsApiService apiService)
    {
        _configuration = configuration;
        _oauthService = oauthService;
        _apiService = apiService;
    }

    [HttpGet("connect")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Connect()
    {
        var clientId = _configuration["LinkedInAds:ClientId"];
        var redirectUri = _configuration["LinkedInAds:RedirectUri"];
        var frontendRedirect = GetFrontendRedirectUrl("connected");
        if (string.IsNullOrWhiteSpace(clientId) ||
            !Uri.TryCreate(redirectUri, UriKind.Absolute, out var callbackUri) ||
            (callbackUri.Scheme != Uri.UriSchemeHttp &&
             callbackUri.Scheme != Uri.UriSchemeHttps) ||
            frontendRedirect is null)
        {
            return Problem(
                title: "LinkedIn Ads OAuth is not configured",
                detail: "Set LinkedInAds:ClientId, a valid HTTP or HTTPS LinkedInAds:RedirectUri, and LinkedInAds:FrontendUrl.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var state = WebEncoders.Base64UrlEncode(
            RandomNumberGenerator.GetBytes(32));
        Response.Cookies.Append(
            StateCookieName,
            state,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = TimeSpan.FromMinutes(10),
                IsEssential = true
            });

        var scopes = _configuration["LinkedInAds:Scopes"];
        var authorizationUrl = QueryHelpers.AddQueryString(
            "https://www.linkedin.com/oauth/v2/authorization",
            new Dictionary<string, string?>
            {
                ["client_id"] = clientId,
                ["redirect_uri"] = callbackUri.AbsoluteUri,
                ["response_type"] = "code",
                ["scope"] = string.IsNullOrWhiteSpace(scopes)
                    ? "r_ads rw_ads"
                    : scopes,
                ["state"] = state
            });

        return Redirect(authorizationUrl);
    }

    [HttpGet("callback")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Callback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        CancellationToken cancellationToken)
    {
        var expectedState = Request.Cookies[StateCookieName];
        Response.Cookies.Delete(
            StateCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            });

        if (string.IsNullOrWhiteSpace(state) ||
            string.IsNullOrWhiteSpace(expectedState) ||
            !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedState),
                Encoding.UTF8.GetBytes(state)))
        {
            return Problem(
                title: "Invalid OAuth state",
                detail: "The OAuth state is missing or does not match the connection request.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!string.IsNullOrWhiteSpace(error))
        {
            var deniedRedirect = GetFrontendRedirectUrl("denied");
            return deniedRedirect is null
                ? Problem(
                    title: "LinkedIn Ads authorization was not completed",
                    detail: "LinkedIn did not grant authorization.",
                    statusCode: StatusCodes.Status400BadRequest)
                : Redirect(deniedRedirect);
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return Problem(
                title: "OAuth authorization code is missing",
                detail: "LinkedIn did not return an authorization code.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await _oauthService.ExchangeCodeAndStoreAccessTokenAsync(
                code,
                cancellationToken);
        }
        catch (LinkedInAdsOAuthException exception)
        {
            return Problem(
                title: "LinkedIn Ads OAuth connection failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }

        var connectedRedirect = GetFrontendRedirectUrl("connected");
        return connectedRedirect is null
            ? Problem(
                title: "LinkedIn Ads connection completed",
                detail: "The account was connected, but LinkedInAds:FrontendUrl is not configured.",
                statusCode: StatusCodes.Status503ServiceUnavailable)
            : Redirect(connectedRedirect);
    }

    [HttpGet("accounts")]
    [ProducesResponseType(typeof(LinkedInAdsAccountsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAccounts(CancellationToken cancellationToken)
    {
        try
        {
            var accounts = await _apiService.ListAccountsAsync(cancellationToken);
            return Ok(new LinkedInAdsAccountsResponse(accounts));
        }
        catch (LinkedInAdsApiException exception)
        {
            return ApiProblem("LinkedIn Ads account request failed", exception);
        }
    }

    [HttpGet("accounts/{accountId}/campaign-groups")]
    [ProducesResponseType(
        typeof(LinkedInAdsCampaignGroupsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetCampaignGroups(
        string accountId,
        CancellationToken cancellationToken)
    {
        try
        {
            var groups = await _apiService.ListCampaignGroupsAsync(
                accountId,
                cancellationToken);
            return Ok(new LinkedInAdsCampaignGroupsResponse(groups));
        }
        catch (LinkedInAdsApiException exception)
        {
            return ApiProblem("LinkedIn Ads campaign group request failed", exception);
        }
    }

    [HttpGet("accounts/{accountId}/campaigns")]
    [ProducesResponseType(
        typeof(LinkedInAdsCampaignsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetCampaigns(
        string accountId,
        CancellationToken cancellationToken)
    {
        try
        {
            var campaigns = await _apiService.ListCampaignsAsync(
                accountId,
                cancellationToken);
            return Ok(new LinkedInAdsCampaignsResponse(campaigns));
        }
        catch (LinkedInAdsApiException exception)
        {
            return ApiProblem("LinkedIn Ads campaign request failed", exception);
        }
    }

    [HttpPost("campaigns")]
    [ProducesResponseType(
        typeof(LinkedInAdsCampaignResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> CreateCampaign(
        [FromBody] CreateLinkedInAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsNumericId(request.AccountId) ||
            !IsNumericId(request.CampaignGroupId))
        {
            return Problem(
                title: "Invalid LinkedIn Ads identifier",
                detail: "Account and campaign group IDs must contain only digits.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
        {
            return Problem(
                title: "Invalid campaign name",
                detail: "Campaign name is required and must be 200 characters or fewer.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!SupportedObjectives.Contains(request.ObjectiveType) ||
            request.CostType is not ("CPC" or "CPM" or "CPV"))
        {
            return Problem(
                title: "Invalid campaign objective or cost type",
                detail: "Choose a supported LinkedIn campaign objective and CPC, CPM, or CPV cost type.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.DailyBudget <= 0 ||
            string.IsNullOrWhiteSpace(request.CurrencyCode) ||
            request.CurrencyCode.Length != 3 ||
            !request.CurrencyCode.All(char.IsAsciiLetter))
        {
            return Problem(
                title: "Invalid campaign budget",
                detail: "Daily budget must be greater than zero and currency must be a three-letter code.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.UnitCost < 0)
        {
            return Problem(
                title: "Invalid campaign unit cost",
                detail: "Unit cost cannot be negative.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if ((request.ScheduleStart is null) != (request.ScheduleEnd is null) ||
            (request.ScheduleStart is not null &&
             (request.ScheduleStart <= 0 ||
              request.ScheduleEnd <= request.ScheduleStart ||
              request.ScheduleEnd > 253402300799999)))
        {
            return Problem(
                title: "Invalid campaign schedule",
                detail: "Provide both schedule dates, with the end after the start.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Format is not ("STANDARD_UPDATE") ||
            request.CreativeSelection is not ("OPTIMIZED" or "ROTATE") ||
            request.OptimizationTargetType is not ("NONE") ||
            request.PacingStrategy is not ("DAILY" or "LIFETIME"))
        {
            return Problem(
                title: "Invalid campaign settings",
                detail: "Choose a supported ad format, creative selection, optimization target, and pacing strategy.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(request.Country) ||
            string.IsNullOrWhiteSpace(request.Language) ||
            !TwoLetterCodeRegex().IsMatch(request.Country) ||
            !TwoLetterCodeRegex().IsMatch(request.Language))
        {
            return Problem(
                title: "Invalid campaign locale",
                detail: "Country and language must be two-letter ISO codes.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(request.LocationUrn) ||
            !GeoUrnRegex().IsMatch(request.LocationUrn))
        {
            return Problem(
                title: "Invalid LinkedIn location",
                detail: "Enter a LinkedIn geo targeting URN, for example urn:li:geo:103644278.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(request.AssociatedEntityUrn) ||
            !OrganizationUrnRegex().IsMatch(request.AssociatedEntityUrn))
        {
            return Problem(
                title: "Invalid LinkedIn organization",
                detail: "Enter the organization URN that will sponsor this campaign, for example urn:li:organization:2414183.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.PoliticalIntent is not ("POLITICAL" or "NOT_POLITICAL"))
        {
            return Problem(
                title: "Invalid political advertising declaration",
                detail: "PoliticalIntent must be POLITICAL or NOT_POLITICAL.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            var campaign = await _apiService.CreateCampaignAsync(
                request,
                cancellationToken);
            return CreatedAtAction(
                nameof(GetCampaigns),
                new { accountId = request.AccountId },
                campaign);
        }
        catch (LinkedInAdsApiException exception)
        {
            return ApiProblem("LinkedIn Ads campaign creation failed", exception);
        }
    }

    [HttpPut("accounts/{accountId}/campaigns/{campaignId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> UpdateCampaign(
        string accountId,
        string campaignId,
        [FromBody] UpdateLinkedInAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsNumericId(accountId) || !IsNumericId(campaignId))
        {
            return Problem(
                title: "Invalid LinkedIn Ads identifier",
                detail: "Account and campaign IDs must contain only digits.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Name is not null &&
            (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200))
        {
            return Problem(
                title: "Invalid campaign name",
                detail: "Campaign name must be between 1 and 200 characters.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Status is not null &&
            request.Status is not ("ACTIVE" or "PAUSED" or "ARCHIVED"))
        {
            return Problem(
                title: "Invalid campaign status",
                detail: "Status must be ACTIVE, PAUSED, or ARCHIVED.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.DailyBudget is <= 0 ||
            (request.DailyBudget is not null &&
             (string.IsNullOrWhiteSpace(request.CurrencyCode) ||
              request.CurrencyCode.Length != 3 ||
              !request.CurrencyCode.All(char.IsAsciiLetter))))
        {
            return Problem(
                title: "Invalid campaign budget",
                detail: "Daily budget must be greater than zero and currency must be a three-letter code.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Name is null &&
            request.Status is null &&
            request.DailyBudget is null)
        {
            return Problem(
                title: "No campaign changes provided",
                detail: "Provide at least one of name, status, or dailyBudget.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await _apiService.UpdateCampaignAsync(
                accountId,
                campaignId,
                request,
                cancellationToken);
            return NoContent();
        }
        catch (LinkedInAdsApiException exception)
        {
            return ApiProblem("LinkedIn Ads campaign update failed", exception);
        }
    }

    [HttpDelete("accounts/{accountId}/campaigns/{campaignId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> DeleteCampaign(
        string accountId,
        string campaignId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _apiService.DeleteCampaignAsync(
                accountId,
                campaignId,
                cancellationToken);
            return NoContent();
        }
        catch (LinkedInAdsApiException exception)
        {
            return ApiProblem("LinkedIn Ads campaign deletion failed", exception);
        }
    }

    [HttpDelete("disconnect")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Disconnect(CancellationToken cancellationToken)
    {
        await _apiService.DisconnectAsync(cancellationToken);
        return NoContent();
    }

    private string? GetFrontendRedirectUrl(string result)
    {
        var frontendUrl = _configuration["LinkedInAds:FrontendUrl"];
        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttp &&
             frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var workspaceUrl = new UriBuilder(frontendUri)
        {
            Path = "/linkedin-ads",
            Query = string.Empty,
            Fragment = string.Empty
        }.Uri.AbsoluteUri;
        return QueryHelpers.AddQueryString(workspaceUrl, "linkedinAds", result);
    }

    private ObjectResult ApiProblem(
        string title,
        LinkedInAdsApiException exception) =>
        Problem(
            title: title,
            detail: exception.Message,
            statusCode: exception.StatusCode);

    private static bool IsNumericId(string value) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Length <= 20 &&
        value.All(char.IsAsciiDigit);

    [GeneratedRegex("^[A-Za-z]{2}$")]
    private static partial Regex TwoLetterCodeRegex();

    [GeneratedRegex("^urn:li:geo:[0-9]+$")]
    private static partial Regex GeoUrnRegex();

    [GeneratedRegex("^urn:li:organization:[0-9]+$")]
    private static partial Regex OrganizationUrnRegex();
}
