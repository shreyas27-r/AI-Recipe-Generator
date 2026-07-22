import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'suggest', pathMatch: 'full' },
  {
    path: 'suggest',
    loadComponent: () => import('./components/suggest.component/suggest.component').then(m => m.SuggestComponent)
  },
  {
    path: 'favorites',
    loadComponent: () => import('./components/favorites.component/favorites.component').then(m => m.FavoritesComponent)
  },
];
