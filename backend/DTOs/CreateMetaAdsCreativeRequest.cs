using System.ComponentModel.DataAnnotations;

namespace MandalAds.Api.DTOs;

/// <summary>Link ad creative details for a new Meta Ads campaign.</summary>
public sealed record CreateMetaAdsCreativeRequest
{
    [Required]
    public required string PageId { get; init; }

    [Required, StringLength(5000, MinimumLength = 1)]
    public required string Message { get; init; }

    [Required, StringLength(255, MinimumLength = 1)]
    public required string Title { get; init; }

    [StringLength(1000)]
    public string? Description { get; init; }

    [Required]
    public required string ImageUrl { get; init; }

    [Required]
    public required string Link { get; init; }

    [Required]
    public required string CallToActionType { get; init; }
}
