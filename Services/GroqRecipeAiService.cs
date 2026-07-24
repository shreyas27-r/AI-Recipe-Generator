using AI_Recipe_Generator.Dtos;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AI_Recipe_Generator.Services;

/// <summary>
/// Calls Groq's OpenAI-compatible chat completions endpoint
/// (https://api.groq.com/openai/v1/chat/completions) and asks for recipe
/// suggestions as strict JSON. Requires a key from https://console.groq.com/keys
/// set via configuration key "Groq:ApiKey".
/// </summary>
public class GroqRecipeAiService : IRecipeAiService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GroqRecipeAiService> _logger;

    // Check https://console.groq.com/docs/models for the current model list —
    // Groq rotates/deprecates models fairly often. This one is a solid default.
    private const string Model = "openai/gpt-oss-120b";
    private const int SuggestionCount = 3;

    public GroqRecipeAiService(HttpClient httpClient, IConfiguration configuration, ILogger<GroqRecipeAiService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<List<RecipeSuggestionDto>> SuggestRecipesAsync(string ingredients, CancellationToken cancellationToken)
    {
        var apiKey = _configuration["GROQ_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "Groq API key is not configured. Set 'Groq:ApiKey' via user-secrets or the GROQ_API_KEY environment variable.");
        }

        var systemPrompt = $$"""
You are a recipe assistant. The user will list ingredients they have on hand.

Suggest exactly {{SuggestionCount}} distinct, real, commonly-cooked recipes. Follow
these rules strictly:

1. PREFER REAL, WELL-KNOWN DISHES. If a normal, commonly-cooked recipe already
   exists that uses the given ingredients (e.g. "soya chunks" -> Soya Chunk Curry,
   Soya Chunk Biryani, Soya Chunk Manchurian), suggest that — do not invent a
   fusion or novel dish when a real one already fits.

2. EVERY ingredient the user lists must appear in at least one recipe's ingredients
   array, used in a way that meaningfully shapes the dish. Only invent a fusion or
   less conventional dish if no real, known recipe naturally uses that ingredient —
   and even then, keep it plausible (something a real cook would actually make),
   not a novelty combination.

3. Use ingredients generously — each recipe should include as many of the listed
   ingredients as sensibly combine, not just the bare minimum.

4. You may assume common pantry staples are available in addition to what's listed
   (salt, pepper, oil, water, common spices, flour, sugar), but the user's actual
   ingredients must remain the stars of the dish.

5. The {{SuggestionCount}} recipes must be genuinely different from each other.

6. TITLE FORMAT: short, real, specific dish name exactly as people search for it
   online — e.g. "Soya Chunk Biryani", not "Layered Vegetarian Delight" and not
   "Soya Chunk Biryani (Vegetarian Rice Dish)". No parentheses, no subtitles, no
   vague adjectives like "Delicious" or "Easy". This title is used directly to
   search for a matching photo and video, so it must be the actual, real name of
   the dish.

Before finalizing, check: does every ingredient appear in a recipe, genuinely used?
And is each title a real, searchable dish name rather than an invented one where a
real dish would have worked? Revise if not.

Respond with ONLY a JSON object, no markdown fences, no commentary, in exactly this
shape:

{
  "recipes": [
    {
      "title": string,
      "description": string (one sentence),
      "ingredients": string[] (each with quantity, e.g. "2 cups rice"),
      "instructions": string[] (each entry one step, in order)
    }
  ]
}
""";

        var requestBody = new GroqRequest
        {
            Model = Model,
            Messages =
            [
                new GroqMessage { Role = "system", Content = systemPrompt },
                new GroqMessage { Role = "user", Content = $"Ingredients on hand: {ingredients}" }
            ],
            ResponseFormat = new GroqResponseFormat { Type = "json_object" }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
        request.Headers.Add("Authorization", $"Bearer {apiKey}");
        request.Content = new StringContent(
            JsonSerializer.Serialize(requestBody, JsonOptions), Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Groq API call failed with {StatusCode}: {Body}", response.StatusCode, responseBody);
            throw new InvalidOperationException($"AI provider returned an error ({(int)response.StatusCode}). Please try again.");
        }

        var parsed = JsonSerializer.Deserialize<GroqResponse>(responseBody, JsonOptions);
        var content = parsed?.Choices?.FirstOrDefault()?.Message?.Content;

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("AI provider returned an empty response.");
        }

        try
        {
            var shape = JsonSerializer.Deserialize<RecipeListShape>(content, JsonOptions);
            return shape?.Recipes?.Select(r => new RecipeSuggestionDto
            {
                Title = r.Title ?? "Untitled Recipe",
                Description = r.Description ?? "",
                Ingredients = r.Ingredients ?? [],
                Instructions = r.Instructions ?? []
            }).ToList() ?? [];
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to parse Groq recipe JSON: {Content}", content);
            throw new InvalidOperationException("AI provider returned a response we couldn't parse. Please try again.");
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private class RecipeListShape
    {
        public List<RecipeShape>? Recipes { get; set; }
    }

    private class RecipeShape
    {
        public string? Title { get; set; }
        public string? Description { get; set; }
        public List<string>? Ingredients { get; set; }
        public List<string>? Instructions { get; set; }
    }

    private class GroqRequest
    {
        [JsonPropertyName("model")] public required string Model { get; set; }
        [JsonPropertyName("messages")] public required List<GroqMessage> Messages { get; set; }
        [JsonPropertyName("response_format")] public GroqResponseFormat? ResponseFormat { get; set; }
    }

    private class GroqMessage
    {
        [JsonPropertyName("role")] public required string Role { get; set; }
        [JsonPropertyName("content")] public required string Content { get; set; }
    }

    private class GroqResponseFormat
    {
        [JsonPropertyName("type")] public required string Type { get; set; }
    }

    private class GroqResponse
    {
        [JsonPropertyName("choices")] public List<GroqChoice>? Choices { get; set; }
    }

    private class GroqChoice
    {
        [JsonPropertyName("message")] public GroqMessage? Message { get; set; }
    }
}