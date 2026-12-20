using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MandalAds.Api.Controllers;

[ApiController]
[Route("api/google-ads")]
public sealed class GoogleAdsController : ControllerBase
{
    private const string StateCookieName = "google-ads-oauth-state";
    private readonly IConfiguration _configuration;

    public GoogleAdsController(IConfiguration configuration)
    {
        _configuration = configuration;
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

        if (string.IsNullOrWhiteSpace(clientId) ||
            !Uri.TryCreate(redirectUri, UriKind.Absolute, out var callbackUri) ||
            (callbackUri.Scheme != Uri.UriSchemeHttp &&
             callbackUri.Scheme != Uri.UriSchemeHttps))
        {
            return Problem(
                title: "Google Ads OAuth is not configured",
                detail: "Set GoogleAds:ClientId and a valid HTTP or HTTPS GoogleAds:RedirectUri.",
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
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public IActionResult Callback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error)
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
            return Problem(
                title: "Google Ads authorization was not completed",
                detail: "Google did not grant authorization.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return Problem(
                title: "OAuth authorization code is missing",
                detail: "Google did not return an authorization code.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new
        {
            success = true,
            message = "OAuth callback received. This test callback did not exchange or store tokens."
        });
    }
}
