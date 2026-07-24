using AI_Recipe_Generator.Data;
using AI_Recipe_Generator.Dtos;
using AI_Recipe_Generator.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Recipe_Generator.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FavoritesController : ControllerBase
{
    private readonly AppDbContext _db;

    public FavoritesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<FavoriteRecipeDto>>> GetAll(CancellationToken ct)
    {
        var favorites = await _db.FavoriteRecipes.OrderByDescending(f => f.CreatedAtUtc).ToListAsync(ct);
        return Ok(favorites.Select(FavoriteRecipeDto.FromEntity));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<FavoriteRecipeDto>> GetById(int id, CancellationToken ct)
    {
        var favorite = await _db.FavoriteRecipes.FindAsync([id], ct);
        return favorite is null ? NotFound() : Ok(FavoriteRecipeDto.FromEntity(favorite));
    }

    [HttpPost]
    public async Task<ActionResult<FavoriteRecipeDto>> Create([FromBody] SaveFavoriteRequestDto request, CancellationToken ct)
    {
        var favorite = new FavoriteRecipe
        {
            Title = request.Title,
            Description = request.Description,
            IngredientsJson = System.Text.Json.JsonSerializer.Serialize(request.Ingredients),
            InstructionsJson = System.Text.Json.JsonSerializer.Serialize(request.Instructions),
            SourceIngredients = request.SourceIngredients,
            ImageUrl = request.ImageUrl,
            YoutubeUrl = request.YoutubeUrl   
        };

        _db.FavoriteRecipes.Add(favorite);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = favorite.Id }, FavoriteRecipeDto.FromEntity(favorite));
    }

    [HttpPut("{id:int}/rating")]
    public async Task<ActionResult<FavoriteRecipeDto>> Rate(int id, [FromBody] RateFavoriteRequestDto request, CancellationToken ct)
    {
        if (request.Rating is < 1 or > 5)
        {
            return BadRequest("Rating must be between 1 and 5.");
        }

        var favorite = await _db.FavoriteRecipes.FindAsync([id], ct);
        if (favorite is null) return NotFound();

        favorite.Rating = request.Rating;
        await _db.SaveChangesAsync(ct);

        return Ok(FavoriteRecipeDto.FromEntity(favorite));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var favorite = await _db.FavoriteRecipes.FindAsync([id], ct);
        if (favorite is null) return NotFound();

        _db.FavoriteRecipes.Remove(favorite);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}