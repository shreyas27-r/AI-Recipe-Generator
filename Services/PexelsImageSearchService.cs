using System.Text.Json;
using System.Text.Json.Serialization;

namespace AI_Recipe_Generator.Services;

public class PexelsImageSearchService : IImageSearchService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PexelsImageSearchService> _logger;

    private const string SearchUrl = "https://api.pexels.com/v1/search";
    private const int CandidatesPerQuery = 12;

    private static readonly string[] GoodWords =
        ["dish", "plate", "bowl", "served", "meal", "cooked", "recipe", "plated",
         "tart", "cake", "dessert", "pastry", "baked", "slice", "sweet", "pudding"];

    private static readonly string[] BadWords =
        ["raw", "fresh ingredients", "ingredients", "cutting board", "unpeeled"];

    // Generic descriptor words too common to identify a SPECIFIC dish — excluded
    // from the title-match bonus so they don't falsely tie unrelated dishes
    // together (e.g. "curry" matching every curry photo regardless of protein).
    private static readonly HashSet<string> GenericWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "sweet", "pudding", "dessert", "dish", "recipe", "food", "style", "classic",
        "traditional", "homemade", "easy", "quick", "delicious", "tasty", "with",
        "and", "the", "indian", "south", "north", "curry", "masala", "gravy", "sauce"
    };

    // Used only to detect base-ingredient mismatches between a photo's alt
    // text and the recipe's ACTUAL ingredient list — not tied to any specific dish.
    private static readonly string[] ProteinWords =
        ["chicken", "mutton", "lamb", "goat", "beef", "pork", "fish", "prawn",
         "shrimp", "egg", "paneer", "soya", "soy", "tofu", "mushroom"];

    public PexelsImageSearchService(HttpClient httpClient, IConfiguration configuration, ILogger<PexelsImageSearchService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> FindRecipeImageAsync(string title, List<string> ingredients, ISet<string> excludedImageUrls, CancellationToken cancellationToken)
    {
        var apiKey = _configuration["PEXELS_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("Pexels API key is not configured; skipping image search for '{Title}'.", title);
            return null;
        }

        var recipeProteins = FindMentionedProteins(string.Join(' ', ingredients));

        foreach (var query in BuildFallbackQueries(title))
        {
            var imageUrl = await SearchOnceAsync(query, title, recipeProteins, excludedImageUrls, apiKey, cancellationToken);
            if (imageUrl is not null) return imageUrl;
        }

        _logger.LogWarning("No usable, non-duplicate Pexels image found for '{Title}'.", title);
        return null;
    }

    private async Task<string?> SearchOnceAsync(string query, string title, HashSet<string> recipeProteins, ISet<string> excludedImageUrls, string apiKey, CancellationToken cancellationToken)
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
        var candidates = JsonSerializer.Deserialize<PexelsSearchResponse>(body, JsonOptions)?.Photos;
        if (candidates is null || candidates.Count == 0) return null;

        var ranked = RankCandidates(candidates, title, recipeProteins);

        // Walk the ranked list and skip anything already used by another recipe
        foreach (var (photo, score) in ranked)
        {
            var imageUrl = photo.Src?.Large2x;
            if (imageUrl is null || excludedImageUrls.Contains(imageUrl)) continue;
            if (score <= DisqualifyingScore) continue;

            return imageUrl;
        }

        return null;
    }

    private const int DisqualifyingScore = -50;

    private static List<(PexelsPhoto photo, int score)> RankCandidates(List<PexelsPhoto> candidates, string title, HashSet<string> recipeProteins)
    {
        var distinctiveWords = title
            .ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 3 && !GenericWords.Contains(w))
            .ToList();

        return candidates
            .Select(photo =>
            {
                var alt = (photo.Alt ?? "").ToLowerInvariant();
                var score = 0;

                foreach (var word in distinctiveWords)
                {
                    if (alt.Contains(word)) score += 6;
                }
                foreach (var good in GoodWords)
                {
                    if (alt.Contains(good)) score += 2;
                }
                foreach (var bad in BadWords)
                {
                    if (alt.Contains(bad)) score -= 3;
                }

                var altProteins = FindMentionedProteins(alt);
                if (altProteins.Count > 0 && recipeProteins.Count > 0 && !altProteins.Overlaps(recipeProteins))
                {
                    score -= 100;
                }

                return (photo, score);
            })
            .OrderByDescending(x => x.score)
            .ToList();
    }

    private static HashSet<string> FindMentionedProteins(string text)
    {
        var lower = text.ToLowerInvariant();
        return ProteinWords.Where(p => lower.Contains(p)).ToHashSet(StringComparer.OrdinalIgnoreCase);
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

        var lastDistinctive = words.AsEnumerable().Reverse().FirstOrDefault(w => w.Length > 3 && !GenericWords.Contains(w));
        if (lastDistinctive is not null)
        {
            queries.Add(lastDistinctive);
        }

        return queries.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private class PexelsSearchResponse { [JsonPropertyName("photos")] public List<PexelsPhoto>? Photos { get; set; } }
    private class PexelsPhoto
    {
        [JsonPropertyName("src")] public PexelsPhotoSrc? Src { get; set; }
        [JsonPropertyName("alt")] public string? Alt { get; set; }
    }
    private class PexelsPhotoSrc { [JsonPropertyName("large2x")] public string? Large2x { get; set; } }
}