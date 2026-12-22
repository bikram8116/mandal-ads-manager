using MandalAds.Api.DTOs;
using System.Security.Cryptography;
using System.Text;
using MandalAds.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MandalAds.Api.Controllers;

[ApiController]
[Route("api/google-ads")]
public sealed class GoogleAdsController : ControllerBase
{
    private const string StateCookieName = "google-ads-oauth-state";
    private readonly IConfiguration _configuration;
    private readonly IGoogleAdsOAuthService _googleAdsOAuthService;
    private readonly IGoogleAdsApiService _googleAdsApiService;

    public GoogleAdsController(
        IConfiguration configuration,
        IGoogleAdsOAuthService googleAdsOAuthService,
        IGoogleAdsApiService googleAdsApiService)
    {
        _configuration = configuration;
        _googleAdsOAuthService = googleAdsOAuthService;
        _googleAdsApiService = googleAdsApiService;
    }

    [HttpGet("connect")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Connect()
    {
        var clientId = _configuration["GoogleAds:ClientId"];
        var redirectUri = _configuration["GoogleAds:RedirectUri"];
        var frontendRedirect = GetFrontendRedirectUrl("connected");

        if (string.IsNullOrWhiteSpace(clientId) ||
            !Uri.TryCreate(redirectUri, UriKind.Absolute, out var callbackUri) ||
            (callbackUri.Scheme != Uri.UriSchemeHttp &&
             callbackUri.Scheme != Uri.UriSchemeHttps) ||
            frontendRedirect is null)
        {
            return Problem(
                title: "Google Ads OAuth is not configured",
                detail: "Set GoogleAds:ClientId, a valid HTTP or HTTPS GoogleAds:RedirectUri, and a valid GoogleAds:FrontendUrl.",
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
            "https://accounts.google.com/o/oauth2/v2/auth",
            new Dictionary<string, string?>
            {
                ["client_id"] = clientId,
                ["redirect_uri"] = callbackUri.AbsoluteUri,
                ["response_type"] = "code",
                ["scope"] = "https://www.googleapis.com/auth/adwords",
                ["access_type"] = "offline",
                ["include_granted_scopes"] = "true",
                ["prompt"] = "consent",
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

        Response.Cookies.Delete(
            StateCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            });

        if (!string.IsNullOrWhiteSpace(error))
        {
            var deniedRedirect = GetFrontendRedirectUrl("denied");
            return deniedRedirect is null
                ? Problem(
                    title: "Google Ads authorization was not completed",
                    detail: "Google did not grant authorization.",
                    statusCode: StatusCodes.Status400BadRequest)
                : Redirect(deniedRedirect);
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return Problem(
                title: "OAuth authorization code is missing",
                detail: "Google did not return an authorization code.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await _googleAdsOAuthService.ExchangeCodeAndStoreRefreshTokenAsync(
                code,
                cancellationToken);
        }
        catch (GoogleAdsOAuthException exception)
        {
            return Problem(
                title: "Google Ads OAuth connection failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }

        var connectedRedirect = GetFrontendRedirectUrl("connected");
        return connectedRedirect is null
            ? Problem(
                title: "Google Ads connection completed",
                detail: "The account was connected, but GoogleAds:FrontendUrl is not configured.",
                statusCode: StatusCodes.Status503ServiceUnavailable)
            : Redirect(connectedRedirect);
    }

    private string? GetFrontendRedirectUrl(string result)
    {
        var frontendUrl = _configuration["GoogleAds:FrontendUrl"];
        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttp &&
             frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var dashboardUrl = new UriBuilder(frontendUri)
        {
            Path = "/google-ads",
            Query = string.Empty,
            Fragment = string.Empty
        }.Uri.AbsoluteUri;

        return QueryHelpers.AddQueryString(
            dashboardUrl,
            "googleAds",
            result);
    }

    [HttpGet("customers")]
    [ProducesResponseType(
        typeof(GoogleAdsAccessibleCustomersResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAccessibleCustomers(
        CancellationToken cancellationToken)
    {
        try
        {
            var resourceNames =
                await _googleAdsApiService.ListAccessibleCustomerResourceNamesAsync(
                    cancellationToken);

            return Ok(new GoogleAdsAccessibleCustomersResponse(resourceNames));
        }
        catch (GoogleAdsApiException exception)
        {
            return Problem(
                title: "Google Ads API request failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpGet("accounts")]
    [ProducesResponseType(
        typeof(GoogleAdsAccountsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAccounts(
        CancellationToken cancellationToken)
    {
        try
        {
            var resourceNames =
                await _googleAdsApiService.ListAccessibleCustomerResourceNamesAsync(
                    cancellationToken);

            var accounts = new List<string>(resourceNames.Count);
            foreach (var resourceName in resourceNames)
            {
                const string customerResourcePrefix = "customers/";
                if (!resourceName.StartsWith(
                        customerResourcePrefix,
                        StringComparison.Ordinal) ||
                    resourceName.Length == customerResourcePrefix.Length ||
                    resourceName.AsSpan(customerResourcePrefix.Length)
                        .Contains('/'))
                {
                    return Problem(
                        title: "Google Ads API returned an invalid customer resource",
                        detail: "The accessible customer list contained a resource name in an unexpected format.",
                        statusCode: StatusCodes.Status502BadGateway);
                }

                accounts.Add(resourceName[customerResourcePrefix.Length..]);
            }

            return Ok(new GoogleAdsAccountsResponse(accounts));
        }
        catch (GoogleAdsApiException exception)
        {
            return Problem(
                title: "Google Ads API request failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpGet("campaigns/{customerId}")]
    [ProducesResponseType(
        typeof(GoogleAdsCampaignsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetCampaigns(
        string customerId,
        CancellationToken cancellationToken)
    {
        try
        {
            var campaigns = await _googleAdsApiService.ListCampaignsAsync(
                customerId,
                cancellationToken);

            return Ok(new GoogleAdsCampaignsResponse(campaigns));
        }
        catch (GoogleAdsApiException exception)
        {
            return Problem(
                title: "Google Ads campaign request failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    [HttpPut("campaigns/{id}")]
    [ProducesResponseType(
        typeof(GoogleAdsCampaignUpdateResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> UpdateCampaign(
        string id,
        [FromBody] UpdateGoogleAdsCampaignRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id) ||
            id.Length > 20 ||
            !id.All(character => character is >= '0' and <= '9'))
        {
            return Problem(
                title: "Invalid campaign ID",
                detail: "Campaign ID must contain only digits.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Name is null &&
            request.Status is null &&
            request.BudgetMicros is null)
        {
            return Problem(
                title: "No campaign changes provided",
                detail: "Provide at least one of name, status, or budgetMicros.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Name is not null &&
            string.IsNullOrWhiteSpace(request.Name))
        {
            return Problem(
                title: "Invalid campaign name",
                detail: "Campaign name cannot be empty.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Status is not null &&
            request.Status is not ("ENABLED" or "PAUSED"))
        {
            return Problem(
                title: "Invalid campaign status",
                detail: "Status must be ENABLED or PAUSED.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.BudgetMicros is <= 0)
        {
            return Problem(
                title: "Invalid campaign budget",
                detail: "BudgetMicros must be greater than zero.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await _googleAdsApiService.UpdateCampaignAsync(
                id,
                request,
                cancellationToken);

            return Ok(new GoogleAdsCampaignUpdateResponse(
                id,
                "Campaign updated successfully."));
        }
        catch (GoogleAdsApiException exception)
        {
            return Problem(
                title: "Google Ads campaign update failed",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }
}
