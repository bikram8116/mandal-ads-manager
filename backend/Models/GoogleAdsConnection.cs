namespace MandalAds.Api.Models;

public sealed class GoogleAdsConnection
{
    public int Id { get; set; }

    public required string EncryptedRefreshToken { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
