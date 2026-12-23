namespace MandalAds.Api.Services;

public sealed class MetaAdsOAuthException : Exception
{
    public MetaAdsOAuthException(
        string message,
        int statusCode,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
