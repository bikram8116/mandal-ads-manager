using System.ComponentModel.DataAnnotations;

namespace MandalAds.Api.DTOs;

/// <summary>Fields to update on a Google Ads campaign.</summary>
public sealed record UpdateGoogleAdsCampaignRequest
{
    [Required]
    [StringLength(20, MinimumLength = 1)]
    [RegularExpression("^[0-9]+$")]
    public required string CustomerId { get; init; }

    [MaxLength(255)]
    public string? Name { get; init; }

    public string? Status { get; init; }

    [Range(1, long.MaxValue)]
    public long? BudgetMicros { get; init; }
}
