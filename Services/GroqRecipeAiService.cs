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
            Suggest exactly {{SuggestionCount}} distinct recipes that primarily use those
            ingredients (you may assume common pantry staples like salt, pepper, oil, water
            are available). Respond with ONLY a JSON object, no markdown fences, no
            commentary, in exactly this shape:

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