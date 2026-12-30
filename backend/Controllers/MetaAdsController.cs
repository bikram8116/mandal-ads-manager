using System.Security.Cryptography;
using System.Text;
using MandalAds.Api.DTOs;
using MandalAds.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MandalAds.Api.Controllers;

[ApiController]
[Route("api/meta-ads")]
public sealed class MetaAdsController : ControllerBase
{
    private const string StateCookieName = "meta-ads-oauth-state";
    private readonly IConfiguration _configuration;
    private readonly IMetaAdsOAuthService _metaAdsOAuthService;
    private readonly IMetaAdsApiService _metaAdsApiService;

    public MetaAdsController(
        IConfiguration configuration,
        IMetaAdsOAuthService metaAdsOAuthService,
        IMetaAdsApiService metaAdsApiService)
    {
        _configuration = configuration;
        _metaAdsOAuthService = metaAdsOAuthService;
        _metaAdsApiService = metaAdsApiService;
    }

    [HttpGet("connect")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Connect()
    {
        var appId = _configuration["MetaAds:AppId"];
        var redirectUri = _configuration["MetaAds:RedirectUri"];

        if (string.IsNullOrWhiteSpace(appId) ||
            !Uri.TryCreate(redirectUri, UriKind.Absolute, out var callbackUri) ||
            (callbackUri.Scheme != Uri.UriSchemeHttp &&
             callbackUri.Scheme != Uri.UriSchemeHttps))
        {
            return Problem(
                title: "Meta Ads OAuth is not configured",
                detail: "Set MetaAds:AppId and a valid HTTP or HTTPS MetaAds:RedirectUri.",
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

        var authorizationUrl = QueryHelpers.AddQueryString(
            "https://www.facebook.com/dialog/oauth",
            new Dictionary<string, string?>
            {
                ["client_id"] = appId,
                ["redirect_uri"] = callbackUri.AbsoluteUri,
                ["response_type"] = "code",
                ["scope"] = "ads_management",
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
        Console.WriteLine($"Authorization Code: {code}");
        Console.WriteLine($"OAuth State: {state}");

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
                    title: "Meta Ads authorization was not completed",
                    detail: "Meta did not grant authorization.",
                    statusCode: StatusCodes.Status400BadRequest)
                : Redirect(deniedRedirect);
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return Problem(
                title: "OAuth authorization code is missing",
                detail: "Meta did not return an authorization code.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await _metaAdsOAuthService.ExchangeCodeAndStoreAccessTokenAsync(
                code,
                cancellationToken);
        }
        catch (MetaAdsOAuthException exception)
        {
            return Problem(
                title: "Meta Ads OAuth connection failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }

        var connectedRedirect = GetFrontendRedirectUrl("connected");
        return connectedRedirect is null
            ? Problem(
                title: "Meta Ads connection completed",
                detail: "The account was connected, but MetaAds:FrontendUrl is not configured.",
                statusCode: StatusCodes.Status503ServiceUnavailable)
            : Redirect(connectedRedirect);
    }

    [HttpGet("accounts")]
    [ProducesResponseType(typeof(MetaAdsAccountsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAccounts(
        CancellationToken cancellationToken)
    {
        try
        {
            var accounts = await _metaAdsApiService.ListAccountsAsync(
                cancellationToken);
            return Ok(new MetaAdsAccountsResponse(accounts));
        }
        catch (MetaAdsApiException exception)
        {
            return Problem(
                title: "Meta Ads account request failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpDelete("disconnect")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Disconnect(
        CancellationToken cancellationToken)
    {
        await _metaAdsApiService.DisconnectAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("campaigns")]
    [ProducesResponseType(
        typeof(MetaAdsCampaignsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetCampaigns(
        [FromQuery] string? accountId,
        CancellationToken cancellationToken)
    {
        try
        {
            var campaigns = await _metaAdsApiService.ListCampaignsAsync(
                accountId ?? string.Empty,
                cancellationToken);
            return Ok(new MetaAdsCampaignsResponse(campaigns));
        }
        catch (MetaAdsApiException exception)
        {
            return Problem(
                title: "Meta Ads campaign request failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpPost("campaigns")]
    [ProducesResponseType(
        typeof(MetaAdsCampaignCreationResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateCampaign(
        [FromBody] CreateMetaAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var campaign = await _metaAdsApiService.CreateCampaignAsync(
                request,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetCampaigns),
                new { accountId = request.AccountId },
                campaign);
        }
        catch (MetaAdsApiException exception)
        {
            return Problem(
                title: "Meta Ads campaign creation failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpPut("campaigns/{id}")]
    [ProducesResponseType(
        typeof(MetaAdsCampaignResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> UpdateCampaign(
        string id,
        [FromBody] UpdateMetaAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var campaign = await _metaAdsApiService.UpdateCampaignAsync(
                id,
                request,
                cancellationToken);
            return Ok(campaign);
        }
        catch (MetaAdsApiException exception)
        {
            return Problem(
                title: "Meta Ads campaign update failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpDelete("campaigns/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> DeleteCampaign(
        string id,
        CancellationToken cancellationToken)
    {
        try
        {
            await _metaAdsApiService.DeleteCampaignAsync(id, cancellationToken);
            return NoContent();
        }
        catch (MetaAdsApiException exception)
        {
            return Problem(
                title: "Meta Ads campaign deletion failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpGet("reports")]
    [ProducesResponseType(
        typeof(MetaAdsCampaignInsightsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetReports(
        [FromQuery] string? accountId,
        [FromQuery] string? datePreset,
        CancellationToken cancellationToken)
    {
        try
        {
            var selectedDatePreset =
                string.IsNullOrWhiteSpace(datePreset) ? "last_30d" : datePreset;
            var insights = await _metaAdsApiService.GetCampaignInsightsAsync(
                accountId ?? string.Empty,
                selectedDatePreset,
                cancellationToken);
            return Ok(new MetaAdsCampaignInsightsResponse(
                selectedDatePreset.Trim().ToLowerInvariant(),
                insights));
        }
        catch (MetaAdsApiException exception)
        {
            return Problem(
                title: "Meta Ads campaign insights request failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    private string? GetFrontendRedirectUrl(string result)
    {
        var frontendUrl = _configuration["MetaAds:FrontendUrl"];
        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttp &&
             frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var metaAdsUrl = new UriBuilder(frontendUri)
        {
            Path = "/meta-ads",
            Query = string.Empty,
            Fragment = string.Empty
        }.Uri.AbsoluteUri;

        return QueryHelpers.AddQueryString(
            metaAdsUrl,
            "metaAds",
            result);
    }
}
