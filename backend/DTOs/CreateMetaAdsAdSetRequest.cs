using System.ComponentModel.DataAnnotations;

namespace MandalAds.Api.DTOs;

/// <summary>Ad set settings for a new Meta Ads campaign.</summary>
public sealed record CreateMetaAdsAdSetRequest
{
    [Required, StringLength(255, MinimumLength = 1)]
    public required string Name { get; init; }

    [Range(1, long.MaxValue)]
    public required long DailyBudget { get; init; }

    [Required]
    public required string BillingEvent { get; init; }

    [Required]
    public required string OptimizationGoal { get; init; }

    public string? BidStrategy { get; init; }

    public long? BidAmount { get; init; }

    /// <summary>Minimum ROAS as a multiplier; for example, 2.0 means 2x.</summary>
    public decimal? RoasAverageFloor { get; init; }

    [Required]
    public required DateTimeOffset StartTime { get; init; }

    public DateTimeOffset? StopTime { get; init; }

    [Required]
    public required CreateMetaAdsTargetingRequest Targeting { get; init; }
}
