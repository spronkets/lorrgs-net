namespace Lorrgs.WarcraftLogs.Configuration;

public sealed class WarcraftLogsApiOptions
{
    public const string SectionName = "WarcraftLogs";

    public string BaseUrl { get; set; } = "https://www.warcraftlogs.com/api/v2/client";

    public string AuthUrl { get; set; } = "https://www.warcraftlogs.com/oauth/token";

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public TimeSpan GraphQlCacheTtl { get; set; } = TimeSpan.FromDays(10);

    /// <summary>
    /// Lifetime of cached rankings that came back empty or with an error, so a boss that has no logs yet
    /// shows new rankings soon instead of after <see cref="GraphQlCacheTtl"/>. Capped at that value.
    /// </summary>
    public TimeSpan EmptyRankingsCacheTtl { get; set; } = TimeSpan.FromHours(1);

    public Dictionary<string, WarcraftLogsEndpointOptions> EditionEndpoints { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public bool HasClientCredentials => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    public bool IsConfigured => HasClientCredentials;

    public WarcraftLogsEndpointOptions ResolveEndpoint(string? edition)
    {
        var defaultEndpoint = new WarcraftLogsEndpointOptions
        {
            BaseUrl = BaseUrl,
            AuthUrl = AuthUrl
        };

        if (string.IsNullOrWhiteSpace(edition) || EditionEndpoints.Count == 0)
        {
            return defaultEndpoint;
        }

        var normalizedKey = NormalizeEditionKey(edition);
        if (EditionEndpoints.TryGetValue(normalizedKey, out var configured) && configured.IsConfigured)
        {
            return configured;
        }

        var trimmedEdition = edition.Trim();
        if (EditionEndpoints.TryGetValue(trimmedEdition, out configured) && configured.IsConfigured)
        {
            return configured;
        }

        return defaultEndpoint;
    }

    private static string NormalizeEditionKey(string edition)
    {
        var key = string.Concat(edition.Where(char.IsLetterOrDigit)).ToLowerInvariant();

        return key switch
        {
            "anniversary" => "anniversary",
            "mistsofpandaria" => "mistsofpandaria",
            "era" => "era",
            "retail" => "retail",
            "forever" => "forever",
            _ => key
        };
    }
}
