import { Routes } from '@angular/router';
import { SectionTab } from '../../shared/components/section-shell/section-shell.component';

const BRAIN_TABS: SectionTab[] = [
  { path: 'today', label: 'Hoy', icon: 'today' },
  { path: 'search', label: 'Buscar', icon: 'search' },
  { path: 'captures', label: 'Mis capturas', icon: 'lightbulb' }
];

export const BRAIN_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../../shared/components/section-shell/section-shell.component').then(m => m.SectionShellComponent),
    data: { heading: 'Cerebro', tabs: BRAIN_TABS },
    children: [
      { path: 'today', loadComponent: () => import('./brain-today.component').then(m => m.BrainTodayComponent) },
      { path: 'search', loadComponent: () => import('./brain-search.component').then(m => m.BrainSearchComponent) },
      { path: 'captures', loadComponent: () => import('./brain-captures.component').then(m => m.BrainCapturesComponent) },
      { path: 'note', loadComponent: () => import('./brain-note.component').then(m => m.BrainNoteComponent) },
      { path: '', pathMatch: 'full', redirectTo: 'today' }
    ]
  }
];
