using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lorrgs.WarcraftLogs.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lorrgs.WarcraftLogs;

public class WarcraftLogsClient(
    ILogger<WarcraftLogsClient> logger,
    IOptions<WarcraftLogsApiOptions> options,
    HttpClient httpClient,
    IMemoryCache cache,
    IHostEnvironment hostEnvironment)
{
    private readonly ILogger<WarcraftLogsClient> _logger = logger;
    private readonly WarcraftLogsApiOptions _options = options.Value;
    private readonly HttpClient _httpClient = httpClient;
    private readonly IMemoryCache _cache = cache;
    private readonly string _graphQlCacheDirectory = InitializeGraphQlCacheDirectory(hostEnvironment.ContentRootPath);

    private const string TokenCacheKeyPrefix = "wcl:oauth_token:";
    private const string GraphQlCacheKeyPrefix = "wcl:gql:";
    private const int TokenRefreshBufferSeconds = 60;
    private const int GraphQlMaxAttempts = 3;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> GraphQlCacheKeyLocks = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> TokenCacheKeyLocks = new(StringComparer.Ordinal);

    private TimeSpan GraphQlCacheDuration =>
        _options.GraphQlCacheTtl < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : _options.GraphQlCacheTtl;

    private TimeSpan EmptyRankingsCacheDuration =>
        _options.EmptyRankingsCacheTtl < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1)
        : _options.EmptyRankingsCacheTtl > GraphQlCacheDuration ? GraphQlCacheDuration
        : _options.EmptyRankingsCacheTtl;

    public async Task<string> GetClientTokenAsync(string authUrl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var tokenCacheKey = BuildTokenCacheKey(authUrl);

        if (_cache.TryGetValue(tokenCacheKey, out object? cachedToken) && cachedToken is string token)
        {
            _logger.LogDebug("Using cached WarcraftLogs token");
            return token;
        }

        var tokenLock = TokenCacheKeyLocks.GetOrAdd(tokenCacheKey, static _ => new SemaphoreSlim(1, 1));
        await tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_cache.TryGetValue(tokenCacheKey, out cachedToken) && cachedToken is string sharedToken)
                return sharedToken;
            _logger.LogInformation("Requesting new WarcraftLogs OAuth token");
            return await RequestNewTokenAsync(authUrl, tokenCacheKey, cancellationToken);
        }
        finally
        {
            tokenLock.Release();
        }
    }

    private async Task<string> RequestNewTokenAsync(string authUrl, string tokenCacheKey, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException(
                "WarcraftLogs client credentials not configured. " +
                "Set WarcraftLogs:ClientId and WarcraftLogs:ClientSecret in configuration.");
        }

        var request = new HttpRequestMessage(HttpMethod.Post, authUrl)
        {
            Content = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("grant_type", "client_credentials"),
                new KeyValuePair<string, string>("client_id", _options.ClientId),
                new KeyValuePair<string, string>("client_secret", _options.ClientSecret),
            ])
        };

        using var response = await SendGraphQlWithRetryAsync(request, cancellationToken);

        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(content);
        var root = doc.RootElement;

        if (!root.TryGetProperty("access_token", out var tokenElement))
        {
            throw new InvalidOperationException("No access_token in WarcraftLogs response");
        }

        var token = tokenElement.GetString();
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("WarcraftLogs access_token is empty");
        }

        var expiresIn = root.TryGetProperty("expires_in", out var expiresElement)
            ? expiresElement.GetInt32()
            : 3600;

        var cacheExpiry = TimeSpan.FromSeconds(Math.Max(expiresIn - TokenRefreshBufferSeconds, 60));
        _cache.Set(tokenCacheKey, token, cacheExpiry);

        _logger.LogInformation("New WarcraftLogs token obtained, expires in {ExpiresIn} seconds", expiresIn);
        return token;
    }

    public async Task<JsonElement> QueryGraphQLAsync(
        string query,
        object? variables = null,
        string? edition = null,
        bool bypassCache = false,
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.ResolveEndpoint(edition);

        var graphQlCacheKey = BuildGraphQlCacheKey(endpoint.BaseUrl, query, variables);
        var graphQlCacheDuration = GraphQlCacheDuration;
        var cacheLock = GraphQlCacheKeyLocks.GetOrAdd(graphQlCacheKey, static _ => new SemaphoreSlim(1, 1));
        await cacheLock.WaitAsync(cancellationToken);

        try
        {
            var cachedDataJson = bypassCache
                ? null
                : await TryReadGraphQlCacheAsync(graphQlCacheKey, graphQlCacheDuration, cancellationToken);
            if (!string.IsNullOrWhiteSpace(cachedDataJson))
            {
                using var cachedDoc = JsonDocument.Parse(cachedDataJson);
                return cachedDoc.RootElement.Clone();
            }

            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDatabasePointsCoolingDown(query);
            var data = await ExecuteGraphQlRequestAsync(endpoint, query, variables, cancellationToken);
            if (IsCacheableGraphQlData(data))
                await WriteGraphQlCacheAsync(graphQlCacheKey, data.GetRawText(), cancellationToken);
            else
                _logger.LogWarning("Skipping incomplete WarcraftLogs GraphQL response cache write");
            return data;
        }
        finally
        {
            cacheLock.Release();
        }
    }

    public async Task<JsonElement?> TryQueryGraphQLFromCacheAsync(
        string query, object? variables = null, string? edition = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.ResolveEndpoint(edition);
        var key = BuildGraphQlCacheKey(endpoint.BaseUrl, query, variables);
        var cacheLock = GraphQlCacheKeyLocks.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await cacheLock.WaitAsync(cancellationToken);
        try
        {
            var json = await TryReadGraphQlCacheAsync(key, GraphQlCacheDuration, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(json)) return null;
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        finally
        {
            cacheLock.Release();
        }
    }

    private async Task<JsonElement> ExecuteGraphQlRequestAsync(
        WarcraftLogsEndpointOptions endpoint,
        string query,
        object? variables,
        CancellationToken cancellationToken)
    {
        var token = await GetClientTokenAsync(endpoint.AuthUrl, cancellationToken);

        var request = new HttpRequestMessage(HttpMethod.Post, endpoint.BaseUrl);
        request.Headers.Add("Authorization", $"Bearer {token}");

        var payload = new
        {
            query,
            variables = variables ?? new { }
        };

        var jsonContent = JsonSerializer.Serialize(payload);
        request.Content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

        using var response = await SendGraphQlWithRetryAsync(request, cancellationToken);

        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(content);

        if (doc.RootElement.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array &&
            errors.GetArrayLength() > 0)
        {
            var parsedErrors = errors.EnumerateArray().Select(ParseGraphQlError).ToArray();
            var partialData = doc.RootElement.TryGetProperty("data", out var partialDataElement)
                ? partialDataElement.Clone()
                : (JsonElement?)null;

            if (parsedErrors.FirstOrDefault(error => IsPointsExhausted(error.Message)) is { } exhausted)
                await StartPointsCooldownAsync(endpoint, token, IsDatabasePoints(exhausted.Message), cancellationToken);

            _logger.LogError("GraphQL errors from WarcraftLogs count={ErrorCount}", parsedErrors.Length);
            throw WarcraftLogsGraphQlException.Create(parsedErrors, partialData);
        }

        if (doc.RootElement.TryGetProperty("data", out var dataElement))
        {
            return dataElement.Clone();
        }

        throw new InvalidOperationException("No data property in WarcraftLogs response");
    }

    // Warcraft Logs reports exhausted points as a GraphQL error inside an HTTP 200, not as a 429.
    // "database points" ration rankings lookups separately (shared by every host for this client) and
    // run out while report and timeline queries still work, so they get their own cooldown.
    private static bool IsPointsExhausted(string? message) =>
        message is not null && message.Contains("points remaining", StringComparison.OrdinalIgnoreCase);

    private static bool IsDatabasePoints(string? message) =>
        message is not null && message.Contains("database points", StringComparison.OrdinalIgnoreCase);

    /// <summary>Rankings lookups (characterRankings, fightRankings, report rankings) spend database points.</summary>
    internal static bool UsesDatabasePoints(string query) =>
        query.Contains("rankings(", StringComparison.OrdinalIgnoreCase);

    private string DatabasePointsCooldownKey => $"wcl:db-points:{_options.ClientId}";

    private static string RateLimitCooldownKey(Uri requestUri, string clientId) =>
        $"wcl:rate-limit:{requestUri.GetLeftPart(UriPartial.Authority)}:{clientId}";

    private void ThrowIfDatabasePointsCoolingDown(string query)
    {
        if (!UsesDatabasePoints(query) ||
            !_cache.TryGetValue(DatabasePointsCooldownKey, out DateTimeOffset retryAt) || retryAt <= DateTimeOffset.UtcNow)
            return;
        _logger.LogWarning("WarcraftLogs rankings lookups paused until {RetryAt}; database points exhausted", retryAt);
        throw new HttpRequestException(
            "Warcraft Logs rankings limit reached. Please retry after the cooldown.", null, HttpStatusCode.TooManyRequests);
    }

    private async Task StartPointsCooldownAsync(WarcraftLogsEndpointOptions endpoint, string token, bool database,
        CancellationToken cancellationToken)
    {
        var cooldown = await ResolvePointsResetAsync(endpoint, token, cancellationToken);
        var resumeAt = DateTimeOffset.UtcNow.Add(cooldown);
        var key = database ? DatabasePointsCooldownKey : RateLimitCooldownKey(new Uri(endpoint.BaseUrl), _options.ClientId);
        _cache.Set(key, resumeAt, cooldown);
        _logger.LogWarning("WarcraftLogs {Kind} points exhausted; pausing those requests until {RetryAt}",
            database ? "database" : "API", resumeAt);
        throw new HttpRequestException(
            database
                ? "Warcraft Logs rankings limit reached. Please retry after the cooldown."
                : "Warcraft Logs rate limit reached. Please retry after the cooldown.",
            null, HttpStatusCode.TooManyRequests);
    }

    private static readonly TimeSpan DefaultPointsCooldown = TimeSpan.FromMinutes(5);

    private async Task<TimeSpan> ResolvePointsResetAsync(WarcraftLogsEndpointOptions endpoint, string token,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint.BaseUrl)
            {
                Content = new StringContent("""{"query":"{ rateLimitData { pointsResetIn } }"}""", Encoding.UTF8,
                    "application/json")
            };
            request.Headers.Add("Authorization", $"Bearer {token}");
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return DefaultPointsCooldown;
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (document.RootElement.TryGetProperty("data", out var data) &&
                data.TryGetProperty("rateLimitData", out var limits) &&
                limits.TryGetProperty("pointsResetIn", out var resetIn) &&
                resetIn.TryGetDouble(out var seconds) && seconds > 0)
                return TimeSpan.FromSeconds(Math.Clamp(seconds, 60, 3600));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning("Could not read WarcraftLogs points reset time exceptionType={ExceptionType}",
                ex.GetType().FullName);
        }
        return DefaultPointsCooldown;
    }

    private static WarcraftLogsGraphQlError ParseGraphQlError(JsonElement error)
    {
        var message = error.ValueKind == JsonValueKind.Object &&
            error.TryGetProperty("message", out var messageElement) &&
            messageElement.ValueKind == JsonValueKind.String
                ? messageElement.GetString()
                : null;
        var path = error.ValueKind == JsonValueKind.Object &&
            error.TryGetProperty("path", out var pathElement) &&
            pathElement.ValueKind == JsonValueKind.Array
                ? pathElement.EnumerateArray().Select(item => item.Clone()).ToArray()
                : [];
        return new WarcraftLogsGraphQlError(message, path, error.Clone(), ClassifyReportFailure(message, path));
    }

    private static WarcraftLogsReportFailureKind? ClassifyReportFailure(
        string? message, IReadOnlyList<JsonElement> path)
    {
        if (string.IsNullOrWhiteSpace(message)) return null;
        var reportPath = path.Any(segment => segment.ValueKind == JsonValueKind.String &&
            segment.GetString() == "reportData") &&
            path.Any(segment => segment.ValueKind == JsonValueKind.String &&
                (segment.GetString() == "report" || IsReportAlias(segment.GetString())));
        if (!reportPath && !message.Contains("report", StringComparison.OrdinalIgnoreCase)) return null;
        if (ContainsAny(message, "private", "permission", "not authorized", "not allowed",
                "access denied", "not have access", "forbidden", "report has been archived", "report is archived"))
            return WarcraftLogsReportFailureKind.Private;
        if (ContainsAny(message, "report not found", "report code not found", "no report found",
                "could not find report", "report does not exist", "unknown report", "report was not found"))
            return WarcraftLogsReportFailureKind.NotFound;
        return null;
    }

    private static bool IsReportAlias(string? value) =>
        value is { Length: > 1 } && value[0] == 'r' && value[1..].All(char.IsAsciiDigit);

    private static bool ContainsAny(string message, params string[] phrases) =>
        phrases.Any(phrase => message.Contains(phrase, StringComparison.OrdinalIgnoreCase));

    public async Task<T> QueryGraphQLAsync<T>(
        string query,
        object? variables = null,
        string? edition = null,
        bool bypassCache = false,
        CancellationToken cancellationToken = default)
    {
        var data = await QueryGraphQLAsync(query, variables, edition, bypassCache, cancellationToken);
        var result = JsonSerializer.Deserialize<T>(data.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        });

        if (result == null)
        {
            throw new InvalidOperationException($"Failed to deserialize GraphQL response into {typeof(T).Name}.");
        }

        return result;
    }

    public async Task RemoveGraphQlCacheEntryAsync(string query, object variables, string edition,
        CancellationToken cancellationToken)
    {
        var endpoint = _options.ResolveEndpoint(edition);
        var key = BuildGraphQlCacheKey(endpoint.BaseUrl, query, variables);
        var cacheLock = GraphQlCacheKeyLocks.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await cacheLock.WaitAsync(cancellationToken);
        try
        {
            File.Delete(BuildGraphQlCacheFilePath(key));
        }
        finally
        {
            cacheLock.Release();
        }
    }

    public void ClearCache()
    {
        var authUrls = _options.EditionEndpoints.Values
            .Select(endpoint => endpoint.AuthUrl)
            .Append(_options.AuthUrl)
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var authUrl in authUrls)
        {
            _cache.Remove(BuildTokenCacheKey(authUrl));
        }

        try
        {
            if (Directory.Exists(_graphQlCacheDirectory))
            {
                var files = Directory.GetFiles(_graphQlCacheDirectory, "*.json");
                foreach (var file in files)
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to clear WarcraftLogs GraphQL file cache");
        }

        _logger.LogInformation("Cleared WarcraftLogs token cache and GraphQL response cache");
    }

    private static string BuildTokenCacheKey(string authUrl)
    {
        if (Uri.TryCreate(authUrl, UriKind.Absolute, out var uri))
        {
            return $"{TokenCacheKeyPrefix}{uri.Host.ToLowerInvariant()}";
        }

        return $"{TokenCacheKeyPrefix}default";
    }

    private static string BuildGraphQlCacheKey(string endpointBaseUrl, string query, object? variables)
    {
        var variablesJson = variables == null ? "{}" : JsonSerializer.Serialize(variables);
        var raw = $"{endpointBaseUrl}|{query}|{variablesJson}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        return $"{GraphQlCacheKeyPrefix}{hash}";
    }

    private static string InitializeGraphQlCacheDirectory(string contentRootPath)
    {
        var path = Path.Combine(contentRootPath, "Data", "cache", "wcl-graphql");
        Directory.CreateDirectory(path);
        return path;
    }

    private string BuildGraphQlCacheFilePath(string graphQlCacheKey)
    {
        var fileHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(graphQlCacheKey))).ToLowerInvariant();
        return Path.Combine(_graphQlCacheDirectory, $"{fileHash}.json");
    }

    private async Task<string?> TryReadGraphQlCacheAsync(string graphQlCacheKey, TimeSpan maxAge,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = BuildGraphQlCacheFilePath(graphQlCacheKey);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var age = DateTimeOffset.UtcNow - new DateTimeOffset(File.GetLastWriteTimeUtc(path));
            if (age > maxAge)
            {
                TryDeleteGraphQlCacheFile(path);
                return null;
            }

            var json = await File.ReadAllTextAsync(path, cancellationToken);
            using var document = JsonDocument.Parse(json);
            if (!IsCacheableGraphQlData(document.RootElement))
            {
                _logger.LogWarning("Discarding incomplete WarcraftLogs GraphQL cache entry");
                TryDeleteGraphQlCacheFile(path);
                return null;
            }
            if (age > EmptyRankingsCacheDuration && IsEmptyRankingsData(document.RootElement))
            {
                _logger.LogInformation("Expiring cached empty WarcraftLogs rankings so new logs can appear");
                TryDeleteGraphQlCacheFile(path);
                return null;
            }
            return json;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (JsonException)
        {
            _logger.LogWarning("Discarding malformed WarcraftLogs GraphQL cache entry");
            TryDeleteGraphQlCacheFile(path);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read WarcraftLogs GraphQL cache file {Path}", path);
            return null;
        }
    }

    private void TryDeleteGraphQlCacheFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Failed to delete WarcraftLogs GraphQL cache file {Path}", path);
        }
    }

    /// <summary>
    /// True for an encounter rankings response (characterRankings or fightRankings) that returned no
    /// rankings, an error, or no encounter at all. These are worth re-checking much sooner than complete data.
    /// </summary>
    internal static bool IsEmptyRankingsData(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("worldData", out var worldData) || worldData.ValueKind != JsonValueKind.Object ||
            !worldData.TryGetProperty("encounter", out var encounter))
            return false;
        // An encounter Warcraft Logs does not know yet (e.g. a newly released raid).
        if (encounter.ValueKind == JsonValueKind.Null) return true;
        if (encounter.ValueKind != JsonValueKind.Object) return false;

        foreach (var field in new[] { "characterRankings", "fightRankings" })
        {
            if (!encounter.TryGetProperty(field, out var rankings)) continue;
            if (rankings.ValueKind != JsonValueKind.Object) return true;
            if (rankings.TryGetProperty("error", out var error) &&
                error.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(error.GetString()))
                return true;
            if (!rankings.TryGetProperty("rankings", out var rows) ||
                rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() == 0)
                return true;
        }
        return false;
    }

    private static bool IsCacheableGraphQlData(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object) return false;
        if (!data.TryGetProperty("reportData", out var reports)) return true;
        if (reports.ValueKind != JsonValueKind.Object) return false;

        foreach (var entry in reports.EnumerateObject())
        {
            var report = entry.Value;
            if (report.ValueKind != JsonValueKind.Object) return false;
            if (report.TryGetProperty("fights", out var fights))
            {
                if (fights.ValueKind != JsonValueKind.Array || fights.GetArrayLength() == 0) return false;
                foreach (var fight in fights.EnumerateArray())
                {
                    if (fight.ValueKind != JsonValueKind.Object) return false;
                    if (fight.TryGetProperty("startTime", out var start) &&
                        fight.TryGetProperty("endTime", out var end) &&
                        (start.ValueKind != JsonValueKind.Number || end.ValueKind != JsonValueKind.Number ||
                         end.GetDouble() <= start.GetDouble())) return false;
                }
            }
            if (report.TryGetProperty("masterData", out var master))
            {
                if (master.ValueKind != JsonValueKind.Object) return false;
                foreach (var field in new[] { "actors", "abilities" })
                    if (master.TryGetProperty(field, out var values) && values.ValueKind != JsonValueKind.Array)
                        return false;
            }
            if (report.TryGetProperty("events", out var events) &&
                (events.ValueKind != JsonValueKind.Object ||
                 !events.TryGetProperty("data", out var rows) || rows.ValueKind != JsonValueKind.Array))
                return false;
        }
        return true;
    }

    private async Task WriteGraphQlCacheAsync(string graphQlCacheKey, string payload,
        CancellationToken cancellationToken)
    {
        var path = BuildGraphQlCacheFilePath(graphQlCacheKey);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await File.WriteAllTextAsync(temporaryPath, payload, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write WarcraftLogs GraphQL cache file {Path}", path);
        }
        finally
        {
            try { File.Delete(temporaryPath); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to remove WarcraftLogs temporary cache file {Path}", temporaryPath);
            }
        }
    }

    private async Task<HttpResponseMessage> SendGraphQlWithRetryAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        var rateLimitCacheKey = RateLimitCooldownKey(request.RequestUri!, _options.ClientId);
        for (var attempt = 1; attempt <= GraphQlMaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_cache.TryGetValue(rateLimitCacheKey, out DateTimeOffset retryAt) && retryAt > DateTimeOffset.UtcNow)
            {
                _logger.LogWarning("WarcraftLogs requests paused until {RetryAt} after an upstream rate limit", retryAt);
                throw new HttpRequestException(
                    "Warcraft Logs rate limit reached. Please retry after the cooldown.",
                    null,
                    HttpStatusCode.TooManyRequests);
            }

            using var clonedRequest = await CloneHttpRequestAsync(request, cancellationToken);
            var response = await _httpClient.SendAsync(clonedRequest, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var cooldown = ResolveRateLimitCooldown(response);
                var resumeAt = DateTimeOffset.UtcNow.Add(cooldown);
                _cache.Set(rateLimitCacheKey, resumeAt, cooldown);
                _logger.LogWarning("WarcraftLogs rate limit reached; pausing requests until {RetryAt}", resumeAt);
                using (response)
                {
                    response.EnsureSuccessStatusCode();
                }
            }

            if (!ShouldRetry(response.StatusCode) || attempt == GraphQlMaxAttempts)
            {
                using (response)
                {
                    response.EnsureSuccessStatusCode();
                }
            }

            var delay = ResolveRetryDelay(response, attempt);
            _logger.LogWarning(
                "WarcraftLogs GraphQL request failed with status {StatusCode}; retrying in {DelayMs}ms (attempt {Attempt}/{MaxAttempts})",
                (int)response.StatusCode,
                (int)delay.TotalMilliseconds,
                attempt,
                GraphQlMaxAttempts);

            response.Dispose();
            await Task.Delay(delay, cancellationToken);
        }

        throw new InvalidOperationException("Failed to execute WarcraftLogs GraphQL request after retries.");
    }

    private static bool ShouldRetry(HttpStatusCode statusCode)
    {
        return statusCode == HttpStatusCode.RequestTimeout ||
               statusCode == HttpStatusCode.BadGateway ||
               statusCode == HttpStatusCode.ServiceUnavailable ||
               statusCode == HttpStatusCode.GatewayTimeout;
    }

    private static TimeSpan ResolveRateLimitCooldown(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is TimeSpan delta && delta > TimeSpan.Zero)
        {
            return delta;
        }

        if (retryAfter?.Date is DateTimeOffset date && date > DateTimeOffset.UtcNow)
        {
            return date - DateTimeOffset.UtcNow;
        }

        return TimeSpan.FromMinutes(1);
    }

    private static TimeSpan ResolveRetryDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is TimeSpan delta && delta > TimeSpan.Zero)
        {
            return CapRetryDelay(delta);
        }

        if (retryAfter?.Date is DateTimeOffset date)
        {
            var fromDate = date - DateTimeOffset.UtcNow;
            if (fromDate > TimeSpan.Zero)
            {
                return CapRetryDelay(fromDate);
            }
        }

        var baseDelayMs = 500;
        var exponentialDelayMs = baseDelayMs * (int)Math.Pow(2, attempt - 1);
        return TimeSpan.FromMilliseconds(Math.Min(exponentialDelayMs, 5000));
    }

    private static TimeSpan CapRetryDelay(TimeSpan delay)
    {
        if (delay < TimeSpan.FromMilliseconds(200))
        {
            return TimeSpan.FromMilliseconds(200);
        }

        if (delay > TimeSpan.FromSeconds(10))
        {
            return TimeSpan.FromSeconds(10);
        }

        return delay;
    }

    private static async Task<HttpRequestMessage> CloneHttpRequestAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy
        };

        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (request.Content is not null)
        {
            var memory = new MemoryStream();
            await request.Content.CopyToAsync(memory, cancellationToken);
            memory.Position = 0;

            var contentClone = new StreamContent(memory);
            foreach (var contentHeader in request.Content.Headers)
            {
                contentClone.Headers.TryAddWithoutValidation(contentHeader.Key, contentHeader.Value);
            }

            clone.Content = contentClone;
        }

        return clone;
    }
}
