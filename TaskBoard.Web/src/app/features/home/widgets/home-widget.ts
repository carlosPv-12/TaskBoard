import { Component, DestroyRef, Directive, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Observable, Subscription, finalize } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBar } from '@angular/material/snack-bar';
import { HomeService } from '../home.service';
import { WidgetSettings, WidgetSize, WidgetType } from '../home.models';

/** Lo común de los widgets con datos: cargar, refrescar, fallar y lanzar acciones. */
@Directive()
export abstract class HomeWidget<T> {
  readonly size = input<WidgetSize>('M');
  readonly settings = input<WidgetSettings | null | undefined>(null);
  /** Cambia al volver a la app: todos se vuelven a cargar. */
  readonly refresh = input(0);

  protected abstract readonly type: WidgetType;
  private readonly home = inject(HomeService);
  protected readonly snackBar = inject(MatSnackBar);

  readonly data = signal<T | null>(null);
  readonly failed = signal(false);
  readonly busy = signal(false);
  /** Para los cronómetros: avanza cada segundo mientras `running` sea cierto. */
  readonly now = signal(Date.now());
  private request?: Subscription;

  constructor() {
    effect(() => {
      this.refresh();
      this.settings();
      untracked(() => this.load());
    });

    // Con un cronómetro en marcha, además, se piden datos cada minuto
    let seconds = 0;
    const clock = setInterval(() => {
      if (!this.running()) return;
      this.now.set(Date.now());
      if (++seconds % 60 === 0) this.load();
    }, 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(clock));
  }

  protected running(): boolean {
    return false;
  }

  load(): void {
    this.request?.unsubscribe();
    this.failed.set(false);
    this.request = this.home.widget<T>(this.type, this.settings()?.areaId).subscribe({
      next: data => {
        this.now.set(Date.now());
        this.data.set(data);
      },
      error: () => this.failed.set(true)
    });
  }

  protected run(action: Observable<unknown>): void {
    this.busy.set(true);
    action.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => this.load(),
      error: error => {
        this.snackBar.open(error.error?.error ?? 'No se pudo guardar.', 'OK', { duration: 4000 });
        this.load();
      }
    });
  }

  /** Segundos desde un instante ISO hasta ahora. */
  protected since(start: string | null | undefined): number {
    return start ? Math.max(0, Math.floor((this.now() - Date.parse(start)) / 1000)) : 0;
  }
}

/** Esqueleto de carga, o el error con su botón. */
@Component({
  selector: 'app-widget-pending',
  imports: [MatButtonModule],
  template: `
    @if (failed()) {
      <p>No se pudo cargar.</p>
      <button mat-button type="button" (click)="retry.emit()">Reintentar</button>
    } @else {
      <span></span><span></span><span></span>
    }
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: 10px; }
    p { margin: 0; color: var(--tb-ink-2); }
    button { align-self: flex-start; }
    span { height: 14px; border-radius: 7px; background: var(--tb-fill); animation: pulse 1.2s ease-in-out infinite; }
    span:nth-child(2) { width: 75%; }
    span:nth-child(3) { width: 50%; }
    @keyframes pulse { 50% { opacity: 0.4; } }
    @media (prefers-reduced-motion: reduce) { span { animation: none; } }
  `
})
export class WidgetPendingComponent {
  readonly failed = input(false);
  readonly retry = output<void>();
}
