namespace AI_Recipe_Generator.Services
{
    public interface IImageSearchService
    {
        public Task<string?> FindRecipeImageAsync(string title, CancellationToken cancellationToken);

    }
}
