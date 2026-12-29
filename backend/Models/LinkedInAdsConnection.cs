namespace MandalAds.Api.Models;

public sealed class LinkedInAdsConnection
{
    public int Id { get; set; }

    public required string EncryptedAccessToken { get; set; }

    public DateTimeOffset ExpiresAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
