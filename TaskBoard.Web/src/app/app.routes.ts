import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth.guard';
import { todayIso } from './shared/utils/local-date';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/login/login.component').then(m => m.LoginComponent)
  },
  {
    path: 'forgot-password',
    loadComponent: () =>
      import('./features/auth/forgot-password/forgot-password.component').then(m => m.ForgotPasswordComponent)
  },
  {
    // Sin guestGuard: quien abre el enlace puede tener la sesión iniciada en este navegador.
    path: 'reset-password',
    loadComponent: () =>
      import('./features/auth/reset-password/reset-password.component').then(m => m.ResetPasswordComponent)
  },
  {
    path: '',
    canActivate: [authGuard],
    children: [
      {
        path: 'home',
        loadComponent: () => import('./features/home/home.component').then(m => m.HomeComponent)
      },
      { path: 'day', pathMatch: 'full', redirectTo: () => `/day/${todayIso()}` },
      {
        path: 'day/:date',
        loadComponent: () => import('./features/day/day.component').then(m => m.DayComponent)
      },
      {
        path: 'tasks',
        loadChildren: () => import('./features/tasks/tasks.routes').then(m => m.TASK_ROUTES)
      },
            {
        path: 'habits',
        loadChildren: () => import('./features/habits/habits.routes').then(m => m.HABIT_ROUTES)
      },
      {
        path: 'gym',
        loadChildren: () => import('./features/gym/gym.routes').then(m => m.GYM_ROUTES)
      },
      {
        path: 'brain',
        loadChildren: () => import('./features/brain/brain.routes').then(m => m.BRAIN_ROUTES)
      },
      {
        path: 'settings',
        children: [
          {
            path: '',
            loadComponent: () => import('./features/settings/settings.component').then(m => m.SettingsComponent)
          },
          {
            path: 'body',
            loadChildren: () => import('./features/settings/body/body.routes').then(m => m.BODY_ROUTES)
          },
          {
            path: 'gym',
            loadComponent: () => import('./features/settings/gym/gym-settings.component').then(m => m.GymSettingsComponent)
          },
          {
            path: 'notifications',
            loadComponent: () =>
              import('./features/settings/notifications/notification-settings.component').then(
                m => m.NotificationSettingsComponent
              )
          },
          {
            path: 'connections',
            loadComponent: () =>
              import('./features/settings/connections/connections.component').then(m => m.ConnectionsComponent)
          },
          {
            path: 'password',
            loadComponent: () =>
              import('./features/settings/password/change-password.component').then(m => m.ChangePasswordComponent)
          }
        ]
      },
      { path: '', pathMatch: 'full', redirectTo: 'home' }
    ]
  },
  { path: '**', redirectTo: '' }
];