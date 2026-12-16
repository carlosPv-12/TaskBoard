import { Routes } from '@angular/router';
import { provideCharts, withDefaultRegisterables } from 'ng2-charts';

// Fichero aparte para que Chart.js solo se descargue al entrar aquí
export const BODY_ROUTES: Routes = [
  {
    path: '',
    providers: [provideCharts(withDefaultRegisterables())],
    loadComponent: () => import('./body.component').then(m => m.BodyComponent)
  }
];
