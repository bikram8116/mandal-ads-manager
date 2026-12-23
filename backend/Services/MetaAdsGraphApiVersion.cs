namespace MandalAds.Api.Services;

internal static class MetaAdsGraphApiVersion
{
    public static bool IsValid(string? version)
    {
        if (string.IsNullOrWhiteSpace(version) ||
            version[0] != 'v')
        {
            return false;
        }

        var parts = version[1..].Split('.');
        return parts.Length == 2 &&
               parts.All(part =>
                   part.Length > 0 &&
                   part.All(character => character is >= '0' and <= '9'));
    }
}
