using AI_Recipe_Generator.Dtos;

namespace AI_Recipe_Generator.Services;

public interface IRecipeAiService
{
    Task<List<RecipeSuggestionDto>> SuggestRecipesAsync(string ingredients, CancellationToken cancellationToken);
}