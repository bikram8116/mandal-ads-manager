namespace MandalAds.Api.Services;

public sealed class GoogleAdsApiException : Exception
{
    public GoogleAdsApiException(
        string message,
        int statusCode,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
