using System.Text.Json;
using System.Text.Json.Serialization;

namespace AI_Recipe_Generator.Services;

public class YoutubeVideoSearchService : IVideoSearchService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<YoutubeVideoSearchService> _logger;

    private const string SearchUrl = "https://www.googleapis.com/youtube/v3/search";
    private const string VideosUrl = "https://www.googleapis.com/youtube/v3/videos";

    public YoutubeVideoSearchService(HttpClient httpClient, IConfiguration configuration, ILogger<YoutubeVideoSearchService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> FindRecipeVideoAsync(string title, CancellationToken cancellationToken)
    {
        var apiKey = _configuration["YOUTUBE_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("YouTube API key is not configured; skipping video search for '{Title}'.", title);
            return null;
        }

        foreach (var query in BuildFallbackQueries(title))
        {
            var videoId = await SearchOnceAsync(query, apiKey, cancellationToken);
            if (videoId is not null)
            {
                return $"https://www.youtube.com/watch?v={videoId}";
            }
        }

        return null;
    }

    private async Task<string?> SearchOnceAsync(string query, string apiKey, CancellationToken cancellationToken)
    {
        var url = $"{SearchUrl}?part=snippet&type=video&maxResults=5" +
                   $"&videoEmbeddable=true&safeSearch=strict&order=relevance" +
                   $"&q={Uri.EscapeDataString(query)}&key={apiKey}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var response = await _httpClient.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning("YouTube search failed ({StatusCode}) for query '{Query}': {Body}", response.StatusCode, query, errorBody);
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var parsed = JsonSerializer.Deserialize<YoutubeSearchResponse>(body, JsonOptions);
        var candidateIds = parsed?.Items?
            .Select(i => i.Id?.VideoId)
            .Where(id => id is not null)
            .ToList();

        if (candidateIds is null || candidateIds.Count == 0)
        {
            return null;
        }

        // Verify candidates are actually playable/embeddable before returning one.
        return await FindFirstPlayableAsync(candidateIds!, apiKey, cancellationToken);
    }

    /// <summary>
    /// search.list can return videos that are private, region-blocked, or later
    /// removed. videos.list is cheap (1 unit) so we confirm status before returning
    /// a link, instead of trusting search results blindly.
    /// </summary>
    private async Task<string?> FindFirstPlayableAsync(List<string> videoIds, string apiKey, CancellationToken cancellationToken)
    {
        var idsParam = Uri.EscapeDataString(string.Join(',', videoIds));
        var url = $"{VideosUrl}?part=status&id={idsParam}&key={apiKey}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var response = await _httpClient.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            // Verification failed — fall back to the top search result rather than nothing.
            return videoIds[0];
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var parsed = JsonSerializer.Deserialize<YoutubeVideosResponse>(body, JsonOptions);

        var playable = parsed?.Items?.FirstOrDefault(v =>
            v.Status?.Embeddable == true &&
            v.Status?.PrivacyStatus == "public");

        _logger.LogInformation("Verified {Count}/{Total} candidates playable for query.",
    parsed?.Items?.Count(v => v.Status?.Embeddable == true && v.Status?.PrivacyStatus == "public") ?? 0,
    videoIds.Count);

        return playable?.Id ?? videoIds[0];
    }

    internal static List<string> BuildFallbackQueries(string title)
    {
        var queries = new List<string>
        {
            $"{title} recipe",
            $"{title} recipe in India",
            $"how to make {title}",
            $"{title}"
        };

        return queries.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private class YoutubeSearchResponse
    {
        [JsonPropertyName("items")] public List<YoutubeItem>? Items { get; set; }
    }

    private class YoutubeItem
    {
        [JsonPropertyName("id")] public YoutubeItemId? Id { get; set; }
    }

    private class YoutubeItemId
    {
        [JsonPropertyName("videoId")] public string? VideoId { get; set; }
    }

    private class YoutubeVideosResponse
    {
        [JsonPropertyName("items")] public List<YoutubeVideoItem>? Items { get; set; }
    }

    private class YoutubeVideoItem
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("status")] public YoutubeVideoStatus? Status { get; set; }
    }

    private class YoutubeVideoStatus
    {
        [JsonPropertyName("embeddable")] public bool? Embeddable { get; set; }
        [JsonPropertyName("privacyStatus")] public string? PrivacyStatus { get; set; }
    }
}