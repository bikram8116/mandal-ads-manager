
using MandalAds.Api.Data;
using MandalAds.Api.DTOs;
using MandalAds.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MandalAds.Api.Controllers;

[ApiController]
[Route("api/campaigns")]
public class CampaignsController : ControllerBase
{
    private readonly AdsDbContext _db;

    public CampaignsController(AdsDbContext db)
    {
        _db = db;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateCampaignRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Campaign name is required.");

        if (request.Headlines.Count < 3 ||
            request.Headlines.Count > 15 ||
            request.Headlines.Any(h =>
                string.IsNullOrWhiteSpace(h) || h.Length > 30))
        {
            return BadRequest(
                "Provide 3-15 unique headlines, maximum 30 characters each.");
        }

        if (request.Descriptions.Count < 2 ||
            request.Descriptions.Count > 4 ||
            request.Descriptions.Any(d =>
                string.IsNullOrWhiteSpace(d) || d.Length > 90))
        {
            return BadRequest(
                "Provide 2-4 unique descriptions, maximum 90 characters each.");
        }

        if (request.Headlines.Distinct(
            StringComparer.OrdinalIgnoreCase).Count()
            != request.Headlines.Count ||
            request.Descriptions.Distinct(
            StringComparer.OrdinalIgnoreCase).Count()
            != request.Descriptions.Count)
        {
            return BadRequest("Duplicate ad text is not allowed.");
        }

        if (!Uri.TryCreate(request.AdFinalUrl,
            UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp &&
             url.Scheme != Uri.UriSchemeHttps))
        {
            return BadRequest("A valid HTTP or HTTPS final URL is required.");
        }

        if (request.BudgetMicros <= 0)
            return BadRequest("Budget must be greater than zero.");

        using var transaction =
            await _db.Database.BeginTransactionAsync();

        var campaign = new Campaign
        {
            Name = request.Name,
            Status = request.Status,
            AdvertisingChannelType =
                request.AdvertisingChannelType,
            BiddingStrategyType =
                request.BiddingStrategyType,
            BudgetMicros = request.BudgetMicros,
            StartDate = request.StartDate,
            EndDate = request.EndDate
        };

        var adGroup = new AdGroup
        {
            Name = request.AdGroupName,
            Status = "ENABLED",
            Campaign = campaign
        };

        var ad = new Advertisement
        {
            Status = "ENABLED",
            FinalUrl = request.AdFinalUrl,
            HeadlinesJson =
                System.Text.Json.JsonSerializer.Serialize(
                    request.Headlines.Select(h => new { text = h })),
            DescriptionsJson =
                System.Text.Json.JsonSerializer.Serialize(
                    request.Descriptions.Select(d => new { text = d })),
            Path1 = request.Path1,
            Path2 = request.Path2,
            AdGroup = adGroup
        };

        _db.Campaigns.Add(campaign);
        _db.AdGroups.Add(adGroup);
        _db.Advertisements.Add(ad);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            success = true,
            message = "Campaign created successfully.",
            campaignId = campaign.Id,
            adGroupId = adGroup.Id,
            adId = ad.Id
        });
    }


    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var campaigns = await _db.Campaigns
            .AsNoTracking()
            .OrderByDescending(c => c.Id)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Status,
                c.AdvertisingChannelType,
                c.BiddingStrategyType,
                c.BudgetMicros,
                c.StartDate,
                c.EndDate,

                AdGroups = c.AdGroups.Select(g => new
                {
                    g.Id,
                    g.Name,
                    g.Status,

                    Ads = g.Ads.Select(a => new
                    {
                        a.Id,
                        a.Status,
                        a.FinalUrl,
                        a.HeadlinesJson,
                        a.DescriptionsJson,
                        a.Path1,
                        a.Path2
                    }).ToList()

                }).ToList()

            })
            .ToListAsync();

        return Ok(campaigns);
    }

}
