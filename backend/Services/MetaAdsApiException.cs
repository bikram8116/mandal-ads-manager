namespace MandalAds.Api.Services;

public sealed class MetaAdsApiException : Exception
{
    public MetaAdsApiException(
        string message,
        int statusCode,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
