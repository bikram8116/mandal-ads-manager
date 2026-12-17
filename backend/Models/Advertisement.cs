
namespace MandalAds.Api.Models;

public class Advertisement
{
    public int Id { get; set; }

    public string Status { get; set; } = "ENABLED";

    public string FinalUrl { get; set; } = "";

    public string HeadlinesJson { get; set; } = "[]";

    public string DescriptionsJson { get; set; } = "[]";

    public string Path1 { get; set; } = "";

    public string Path2 { get; set; } = "";

    public int AdGroupId { get; set; }

    public AdGroup? AdGroup { get; set; }
}
