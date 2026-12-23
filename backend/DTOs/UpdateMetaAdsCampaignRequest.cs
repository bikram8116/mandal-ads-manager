using System.ComponentModel.DataAnnotations;

namespace MandalAds.Api.DTOs;

/// <summary>Fields to update on an existing Meta Ads campaign.</summary>
public sealed record UpdateMetaAdsCampaignRequest
{
    [StringLength(255, MinimumLength = 1)]
    public string? Name { get; init; }

    public string? Status { get; init; }
}
