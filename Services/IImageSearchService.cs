namespace AI_Recipe_Generator.Services;

public interface IImageSearchService
{
    Task<string?> FindRecipeImageAsync(string title, List<string> ingredients, ISet<string> excludedImageUrls, CancellationToken cancellationToken);
}