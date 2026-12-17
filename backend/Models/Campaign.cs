
namespace MandalAds.Api.Models;

public class Campaign
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string Status { get; set; } = "PAUSED";

    public string AdvertisingChannelType { get; set; } = "SEARCH";

    public string BiddingStrategyType { get; set; } =
        "MAXIMIZE_CLICKS";

    public long BudgetMicros { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public List<AdGroup> AdGroups { get; set; } = new();
}
