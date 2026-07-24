import { Component, inject, OnInit, signal } from '@angular/core';
import { FavoriteRecipe } from '../../models/recipe.model';
import { RecipeApiService } from '../../services/recipe-api.service';

@Component({
  selector: 'app-favorites.component',
  imports: [],
  templateUrl: './favorites.component.html',
  styleUrl: './favorites.component.css',
})
export class FavoritesComponent implements OnInit {
  private readonly api = inject(RecipeApiService);
  favorites = signal<FavoriteRecipe[]>([]);
  selectedRecipe = signal<FavoriteRecipe | null>(null);

  stars = [1, 2, 3, 4, 5];

  ngOnInit() {
    this.api.getFavorites().subscribe((f) => this.favorites.set(f));
  }

  rate(recipe: FavoriteRecipe, rating: number) {
    this.api.rateFavorite(recipe.id, rating).subscribe((updated) => {
      this.favorites.update((list) => list.map((f) => (f.id === updated.id ? updated : f)));
    });
  }

  remove(id: number) {
    this.api.deleteFavorite(id).subscribe(() => {
      this.favorites.update((list) => list.filter((f) => f.id !== id));
    });
  }

  viewDetails(id: number) {
    if (this.selectedRecipe()?.id === id) {
      this.selectedRecipe.set(null);
      return;
    }


    this.api.getById(id).subscribe(recipe => {
      this.selectedRecipe.set(recipe);
    });
  }
}
