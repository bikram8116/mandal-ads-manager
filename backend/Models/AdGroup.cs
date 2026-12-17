
namespace MandalAds.Api.Models;

public class AdGroup
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string Status { get; set; } = "ENABLED";

    public string Type { get; set; } = "SEARCH_STANDARD";

    public int CampaignId { get; set; }

    public Campaign? Campaign { get; set; }

    public List<Advertisement> Ads { get; set; } = new();
}
