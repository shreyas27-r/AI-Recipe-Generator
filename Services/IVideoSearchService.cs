namespace AI_Recipe_Generator.Services;

public interface IVideoSearchService
{
    Task<string?> FindRecipeVideoAsync(string title, CancellationToken cancellationToken);
}