using System.ComponentModel.DataAnnotations;

namespace MandalAds.Api.DTOs;

/// <summary>Audience and placement settings for a Meta Ads ad set.</summary>
public sealed record CreateMetaAdsTargetingRequest
{
    [Range(18, 65)]
    public int AgeMin { get; init; } = 18;

    [Range(18, 65)]
    public int AgeMax { get; init; } = 65;

    public IReadOnlyList<int> Genders { get; init; } = [];

    [Required]
    public required IReadOnlyList<string> Locations { get; init; }

    public IReadOnlyList<string> Interests { get; init; } = [];

    [Required]
    public required IReadOnlyList<string> Placements { get; init; }
}
