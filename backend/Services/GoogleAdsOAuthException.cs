namespace MandalAds.Api.Services;

public sealed class GoogleAdsOAuthException : Exception
{
    public GoogleAdsOAuthException(
        string message,
        int statusCode,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
