import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { FavoriteRecipe, RecipeSuggestion } from '../models/recipe.model';

@Injectable({ providedIn: 'root' })
export class RecipeApiService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBaseUrl;

  suggest(ingredients: string) {
    return this.http.post<RecipeSuggestion[]>(`${this.base}/recipes/suggest`, { ingredients });
  }

  getFavorites() {
    return this.http.get<FavoriteRecipe[]>(`${this.base}/favorites`);
  }

  saveFavorite(suggestion: RecipeSuggestion, sourceIngredients: string) {
    return this.http.post<FavoriteRecipe>(`${this.base}/favorites`, {
      title: suggestion.title,
      description: suggestion.description,
      ingredients: suggestion.ingredients,
      instructions: suggestion.instructions,
      imageUrl: suggestion.imageUrl,
      youtubeUrl: suggestion.youtubeUrl,   
      sourceIngredients
    });
  }

  rateFavorite(id: number, rating: number) {
    return this.http.put<FavoriteRecipe>(`${this.base}/favorites/${id}/rating`, { rating });
  }

  deleteFavorite(id: number) {
    return this.http.delete<void>(`${this.base}/favorites/${id}`);
  }

  getById(id: number) {
    return this.http.get<FavoriteRecipe>(`${this.base}/favorites/${id}`)
  }
}
