using System.Text.Json;
using System.Text.Json.Serialization;

namespace AI_Recipe_Generator.Services;

public class PexelsImageSearchService : IImageSearchService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PexelsImageSearchService> _logger;

    private const string SearchUrl = "https://api.pexels.com/v1/search";
    private const int CandidatesPerQuery = 6;

    // Alt-text words that suggest this is a finished, plated dish (good).
    private static readonly string[] GoodWords =
        ["dish", "plate", "bowl", "served", "meal", "cooked", "recipe", "smoothie", "drink", "glass", "cup", "plated"];

    // Alt-text words that suggest this is just raw/prepped ingredients (bad).
    private static readonly string[] BadWords =
        ["raw", "fresh ingredients", "ingredients", "cutting board", "sliced on", "whole fruit", "unpeeled"];

    public PexelsImageSearchService(HttpClient httpClient, IConfiguration configuration, ILogger<PexelsImageSearchService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> FindRecipeImageAsync(string title, CancellationToken cancellationToken)
    {
        var apiKey = _configuration["PEXELS_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("Pexels API key is not configured; skipping image search for '{Title}'.", title);
            return null;
        }

        foreach (var query in BuildFallbackQueries(title))
        {
            var imageUrl = await SearchOnceAsync(query, apiKey, cancellationToken);
            if (imageUrl is not null)
            {
                return imageUrl;
            }
        }

        return null;
    }

    private async Task<string?> SearchOnceAsync(string query, string apiKey, CancellationToken cancellationToken)
    {
        var url = $"{SearchUrl}?query={Uri.EscapeDataString(query)}&per_page={CandidatesPerQuery}&orientation=landscape";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Authorization", apiKey);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Pexels search failed ({StatusCode}) for query '{Query}'.", response.StatusCode, query);
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var parsed = JsonSerializer.Deserialize<PexelsSearchResponse>(body, JsonOptions);
        var candidates = parsed?.Photos;

        if (candidates is null || candidates.Count == 0)
        {
            return null;
        }

        var best = PickBestCandidate(candidates);
        return best?.Src?.Large2x;
    }

    /// <summary>
    /// Ranks candidates using their Pexels alt-text: prefers photos that read like a
    /// finished dish (good words) and penalizes ones that read like raw ingredient
    /// prep (bad words). Falls back to the first result if nothing scores positively.
    /// </summary>
    private static PexelsPhoto PickBestCandidate(List<PexelsPhoto> candidates)
    {
        var scored = candidates
            .Select(photo =>
            {
                var alt = (photo.Alt ?? "").ToLowerInvariant();
                var score = 0;

                foreach (var good in GoodWords)
                {
                    if (alt.Contains(good)) score += 2;
                }

                foreach (var bad in BadWords)
                {
                    if (alt.Contains(bad)) score -= 3;
                }

                return (photo, score);
            })
            .OrderByDescending(x => x.score)
            .ToList();

        return scored[0].photo;
    }

    internal static List<string> BuildFallbackQueries(string title)
    {
        var words = title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var queries = new List<string> { $"{title} recipe dish" };

        for (var i = 1; i < words.Count; i++)
        {
            queries.Add(string.Join(' ', words.Skip(i)));
        }

        if (words.Count > 1)
        {
            queries.Add($"{words[^1]} recipe dish");
        }

        queries.Add("recipe dish");

        return queries.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private class PexelsSearchResponse
    {
        [JsonPropertyName("photos")] public List<PexelsPhoto>? Photos { get; set; }
    }

    private class PexelsPhoto
    {
        [JsonPropertyName("src")] public PexelsPhotoSrc? Src { get; set; }
        [JsonPropertyName("alt")] public string? Alt { get; set; }
    }

    private class PexelsPhotoSrc
    {
        [JsonPropertyName("large2x")] public string? Large2x { get; set; }
        [JsonPropertyName("original")] public string? Original { get; set; }
    }
}