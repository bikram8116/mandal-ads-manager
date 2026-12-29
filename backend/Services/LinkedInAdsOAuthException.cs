namespace MandalAds.Api.Services;

public sealed class LinkedInAdsOAuthException : Exception
{
    public LinkedInAdsOAuthException(
        string message,
        int statusCode,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
