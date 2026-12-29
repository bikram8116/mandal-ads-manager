namespace MandalAds.Api.Services;

public sealed class LinkedInAdsApiException : Exception
{
    public LinkedInAdsApiException(
        string message,
        int statusCode,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
