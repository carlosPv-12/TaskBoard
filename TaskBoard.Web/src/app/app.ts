import { Component, computed, effect, inject, signal } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { MatBottomSheet, MatBottomSheetModule } from '@angular/material/bottom-sheet';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { AuthService } from './core/auth/auth.service';
import { NativeService } from './core/native/native.service';
import { NotificationService } from './core/notifications/notification.service';
import { BrainService } from './features/brain/brain.service';
import { UpdateService } from './core/update/update.service';
import { ConnectivityService } from './core/offline/connectivity.service';
import { OfflineGymService } from './features/gym/offline/offline-gym.service';
import { CaptureQueueService } from './features/brain/capture-queue.service';
import { ActiveSessionService } from './features/gym/services/active-session.service';
import { TimerWatchService } from './features/time/timer-watch.service';
import { RestControlsComponent } from './features/gym/rest-controls/rest-controls.component';

type Section = 'home' | 'tasks' | 'habits' | 'gym' | 'brain';

interface NavItem {
  path: string;
  label: string;
  icon: string;
  section: Section;
}

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatBottomSheetModule, MatButtonModule, MatIconModule, RestControlsComponent],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  host: { '(window:scroll)': 'onScroll()' }
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly native = inject(NativeService);
  protected readonly activeSession = inject(ActiveSessionService);
  private readonly router = inject(Router);
  protected readonly brain = inject(BrainService);
  private readonly sheet = inject(MatBottomSheet);
  protected readonly updates = inject(UpdateService);
  protected readonly connectivity = inject(ConnectivityService);
  protected readonly offlineGym = inject(OfflineGymService);
  private readonly document = inject(DOCUMENT);

  protected readonly navItems: NavItem[] = [
    { path: '/home', label: 'Inicio', icon: 'home', section: 'home' },
    { path: '/tasks', label: 'Tareas', icon: 'checklist', section: 'tasks' },
    { path: '/habits', label: 'Hábitos', icon: 'self_improvement', section: 'habits' },
    { path: '/gym', label: 'Gimnasio', icon: 'fitness_center', section: 'gym' },
    { path: '/brain', label: 'Cerebro', icon: 'psychology', section: 'brain' }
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

    this.updates.init();

    // Envía las capturas que quedaron sin conexión
    inject(CaptureQueueService);

    // La hoja de «+ Idea» se descarga por adelantado: tiene que abrirse también sin conexión
    effect(() => {
      if (this.brain.connected()) void this.loadCaptureSheet().catch(() => {});
    });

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

  protected async capture(): Promise<void> {
    const { CaptureSheetComponent } = await this.loadCaptureSheet();
    this.sheet.open(CaptureSheetComponent);
  }

  private loadCaptureSheet() {
    return import('./features/brain/capture-sheet.component');
  }

  protected onScroll(): void {
    this.scrolled.set(window.scrollY > 4);
  }
}
