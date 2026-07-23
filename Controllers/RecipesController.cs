using AI_Recipe_Generator.Dtos;
using AI_Recipe_Generator.Services;
using Microsoft.AspNetCore.Mvc;

namespace AI_Recipe_Generator.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RecipesController : ControllerBase
{
    private readonly IRecipeAiService _aiService;
    private readonly IImageSearchService _imageService;
    private readonly ILogger<RecipesController> _logger;

    public RecipesController(
        IRecipeAiService aiService,
        IImageSearchService imageService,
        ILogger<RecipesController> logger)
    {
        _aiService = aiService;
        _imageService = imageService;
        _logger = logger;
    }

    [HttpPost("suggest")]
    public async Task<ActionResult<List<RecipeSuggestionDto>>> Suggest(
        [FromBody] IngredientsRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Ingredients))
        {
            return BadRequest("Please provide at least one ingredient.");
        }

        try
        {
            var suggestions = await _aiService.SuggestRecipesAsync(request.Ingredients, cancellationToken);

            await Task.WhenAll(suggestions.Select(async recipe =>
            {
                recipe.ImageUrl = await _imageService.FindRecipeImageAsync(recipe.Title, cancellationToken);
            }));

            return Ok(suggestions);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Recipe suggestion failed");
            return Problem(detail: ex.Message, statusCode: StatusCodes.Status502BadGateway, title: "AI generation failed");
        }
    }
}