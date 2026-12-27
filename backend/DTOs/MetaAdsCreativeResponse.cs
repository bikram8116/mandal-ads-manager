namespace MandalAds.Api.DTOs;

/// <summary>Page post and destination fields used by a Meta ad creative.</summary>
public sealed record MetaAdsCreativeResponse(
    string? Id,
    string? Name,
    string? PageId,
    string? Message,
    string? Title,
    string? Description,
    string? ImageUrl,
    string? Link,
    string? CallToActionType);
