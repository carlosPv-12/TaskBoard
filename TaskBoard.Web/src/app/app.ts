import { Component, computed, effect, inject, signal } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { AuthService } from './core/auth/auth.service';
import { NativeService } from './core/native/native.service';
import { NotificationService } from './core/notifications/notification.service';
import { ActiveSessionService } from './features/gym/services/active-session.service';
import { TimerWatchService } from './features/time/timer-watch.service';
import { RestControlsComponent } from './features/gym/rest-controls/rest-controls.component';

type Section = 'home' | 'tasks' | 'habits' | 'gym';

interface NavItem {
  path: string;
  label: string;
  icon: string;
  section: Section;
}

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatButtonModule, MatIconModule, RestControlsComponent],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  host: { '(window:scroll)': 'onScroll()' }
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly native = inject(NativeService);
  protected readonly activeSession = inject(ActiveSessionService);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);

  protected readonly navItems: NavItem[] = [
    { path: '/home', label: 'Inicio', icon: 'home', section: 'home' },
    { path: '/tasks', label: 'Tareas', icon: 'checklist', section: 'tasks' },
    { path: '/habits', label: 'Hábitos', icon: 'self_improvement', section: 'habits' },
    { path: '/gym', label: 'Gimnasio', icon: 'fitness_center', section: 'gym' }
  ];

  /** La barra superior pasa a "cristal" (translúcida con desenfoque) en cuanto hay scroll. */
  protected readonly scrolled = signal(false);

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map(event => event.urlAfterRedirects)
    ),
    { initialValue: this.router.url }
  );

  /** La barra "en curso" sobra dentro del propio entreno. */
  protected readonly onActiveSession = computed(() => {
    const id = this.activeSession.session()?.id;
    return id !== undefined && new RegExp(`^/gym/sessions/${id}(\\?|$)`).test(this.url());
  });

  // La vista de un día cuelga de Inicio
  private readonly section = computed(() =>
    this.url().startsWith('/day')
      ? 'home'
      : (this.navItems.find(item => this.url().startsWith(item.path))?.section ?? null)
  );

  constructor() {
    // Iconos redondeados (Material Symbols Rounded), más cercanos a SF Symbols
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-rounded');

    // Botón atrás, teclado, barra de estado y splash (solo dentro del APK)
    this.native.init();

    // Recordatorios locales: se programan al iniciar sesión y se recalculan con cada cambio
    inject(NotificationService);

    // «¿Has terminado?» cuando el cronómetro cumple lo previsto
    inject(TimerWatchService);

    // El acento de color depende de la sección: se marca en <html> para que llegue
    // también a menús, diálogos y avisos, que se pintan fuera del <main>.
    effect(() => {
      const section = this.section();
      const root = this.document.documentElement;
      if (section) {
        root.dataset['section'] = section;
      } else {
        delete root.dataset['section'];
      }
    });
  }

  protected onScroll(): void {
    this.scrolled.set(window.scrollY > 4);
  }
}
