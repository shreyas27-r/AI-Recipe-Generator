namespace AI_Recipe_Generator.Models
{
    public class FavoriteRecipe
    {
        public int Id { get; set; }
        public required string Title { get; set; }
        public required string Description { get; set; }

        // Stored as JSON text — simplest for SQLite in a beginner project
        public required string IngredientsJson { get; set; }
        public required string InstructionsJson { get; set; }

        public required string SourceIngredients { get; set; } // what the user originally typed
        public string? ImageUrl { get; set; }
        public int? Rating { get; set; } // 1-5, null until rated
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public string? YoutubeUrl { get; set; }
    }
}
