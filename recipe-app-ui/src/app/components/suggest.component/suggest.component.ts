import { Component, inject, signal } from '@angular/core';
import { RecipeSuggestion } from '../../models/recipe.model';
import { RecipeApiService } from '../../services/recipe-api.service';
import { FormsModule } from '@angular/forms';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'app-suggest.component',
  imports: [FormsModule, CommonModule],
  templateUrl: './suggest.component.html',
  styleUrl: './suggest.component.css',
})
export class SuggestComponent {
  private readonly api = inject(RecipeApiService);

  ingredients = signal('');
  isLoading = signal(false);
  error = signal<string | null>(null);
  suggestions = signal<RecipeSuggestion[]>([]);
  savedTitles = signal<Set<string>>(new Set());

  search() {
    const value = this.ingredients().trim();
    if (!value) { this.error.set('Enter at least one ingredient.'); return; }

    this.isLoading.set(true);
    this.error.set(null);
    this.api.suggest(value).subscribe({
      next: (results) => { this.suggestions.set(results); this.isLoading.set(false); },
      error: () => { this.error.set('Could not get suggestions. Try again.'); this.isLoading.set(false); }
    });
  }

  save(suggestion: RecipeSuggestion) {
    this.api.saveFavorite(suggestion, this.ingredients()).subscribe({
      next: () => this.savedTitles.update((s) => new Set(s).add(suggestion.title)),
      error: () => this.error.set('Could not save that recipe.')
    });
  }
}
