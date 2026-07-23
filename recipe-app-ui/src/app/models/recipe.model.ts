export interface RecipeSuggestion {
  title: string;
  description: string;
  ingredients: string[];
  instructions: string[];
  imageUrl?: string;
}

export interface FavoriteRecipe {
  id: number;
  title: string;
  description: string;
  ingredients: string[];
  instructions: string[];
  sourceIngredients: string;
  rating: number | null;
  createdAtUtc: string;
  imageUrl?: string;
}
