namespace AI_Recipe_Generator.Dtos;

// ---- AI suggestion flow (ephemeral, not saved) ----
public class IngredientsRequestDto
{
    public required string Ingredients { get; set; } // e.g. "chicken, spinach, garlic, rice"
}

public class RecipeSuggestionDto
{
    public required string Title { get; set; }
    public required string Description { get; set; }
    public List<string> Ingredients { get; set; } = [];
    public List<string> Instructions { get; set; } = [];
    public string? ImageUrl { get; set; }
    public string? YoutubeUrl { get; set; }
}

// ---- Favorites CRUD ----
public class SaveFavoriteRequestDto
{
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required List<string> Ingredients { get; set; }
    public required List<string> Instructions { get; set; }
    public required string SourceIngredients { get; set; }
    public string? ImageUrl { get; set; }
    public string? YoutubeUrl { get; set; }
}

public class RateFavoriteRequestDto
{
    public required int Rating { get; set; } // 1-5
}

public class FavoriteRecipeDto
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public List<string> Ingredients { get; set; } = [];
    public List<string> Instructions { get; set; } = [];
    public required string SourceIngredients { get; set; }
    public string? ImageUrl { get; set; }
    public string? YoutubeUrl { get; set; }
    public int? Rating { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public static FavoriteRecipeDto FromEntity(Models.FavoriteRecipe r) => new()
    {
        Id = r.Id,
        Title = r.Title,
        Description = r.Description,
        Ingredients = System.Text.Json.JsonSerializer.Deserialize<List<string>>(r.IngredientsJson) ?? [],
        Instructions = System.Text.Json.JsonSerializer.Deserialize<List<string>>(r.InstructionsJson) ?? [],
        SourceIngredients = r.SourceIngredients,
        ImageUrl = r.ImageUrl,
        YoutubeUrl = r.YoutubeUrl,
        Rating = r.Rating,
        CreatedAtUtc = r.CreatedAtUtc
    };
}