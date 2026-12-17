
namespace MandalAds.Api.DTOs
{
    public class CreateCampaignRequest
    {
        public string Name { get; set; } = "";

        public string Status { get; set; } = "PAUSED";

        public string AdvertisingChannelType { get; set; } = "SEARCH";

        public string BiddingStrategyType { get; set; } =
            "MAXIMIZE_CLICKS";

        public long BudgetMicros { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        public string AdGroupName { get; set; } = "";

        public string AdFinalUrl { get; set; } = "";

        public List<string> Headlines { get; set; } = new();

        public List<string> Descriptions { get; set; } = new();

        public string Path1 { get; set; } = "";

        public string Path2 { get; set; } = "";
    }
}
