namespace MandalAds.Api.DTOs;

/// <summary>Audience and placement targeting for a Meta ad set.</summary>
public sealed record MetaAdsTargetingResponse(
    int? AgeMin,
    int? AgeMax,
    IReadOnlyList<int>? Genders,
    IReadOnlyList<string>? Locations,
    IReadOnlyList<string>? Interests,
    IReadOnlyList<string>? Placements);
