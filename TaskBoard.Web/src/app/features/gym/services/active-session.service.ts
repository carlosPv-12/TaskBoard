import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { filter } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { WorkoutSession } from '../models/workout-session.models';
import { sessionProgress } from '../utils/exercise-progress';
import { WorkoutSessionService } from './workout-session.service';

const STALE_HOURS = 4;

/** El entreno en curso: lo comparten la barra fija, la pestaña Entreno y el detalle. */
@Injectable({ providedIn: 'root' })
export class ActiveSessionService {
  private readonly sessions = inject(WorkoutSessionService);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);

  readonly session = signal<WorkoutSession | null>(null);
  private readonly now = signal(Date.now());
  private asked = false;

  /** Segundos desde que empezó (0 si no hay entreno). */
  readonly elapsedSeconds = computed(() => {
    const started = this.session()?.startedAt;
    return started ? Math.max(0, Math.floor((this.now() - new Date(started).getTime()) / 1000)) : 0;
  });

  /** «Ejercicio 3 de 8 · quedan 5»; null si el entreno no tiene ejercicios. */
  readonly progress = computed(() => sessionProgress(this.session()));

  /** "47:12" o "1:05:09". */
  readonly elapsedText = computed(() => {
    const total = this.elapsedSeconds();
    const h = Math.floor(total / 3600);
    const m = Math.floor((total % 3600) / 60);
    const s = total % 60;
    const pad = (n: number) => String(n).padStart(2, '0');
    return h > 0 ? `${h}:${pad(m)}:${pad(s)}` : `${pad(m)}:${pad(s)}`;
  });

  constructor() {
    setInterval(() => this.now.set(Date.now()), 1000);

    // Al iniciar sesión se consulta; al cerrarla se olvida
    effect(() => {
      if (this.auth.isAuthenticated()) {
        this.refresh();
      } else {
        this.session.set(null);
        this.asked = false;
      }
    });

    // Al volver a la app desde otra pestaña o desde segundo plano
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible' && this.auth.isAuthenticated()) this.refresh();
    });
  }

  refresh(): void {
    this.sessions.getActive().subscribe({
      next: session => {
        this.session.set(session ?? null);
        if (session) this.askIfForgotten(session);
      },
      error: () => undefined // sin red: se queda lo que había
    });
  }

  set(session: WorkoutSession | null): void {
    this.session.set(session);
  }

  /** Un entreno con más de 4 horas casi seguro se olvidó de terminar. */
  private askIfForgotten(session: WorkoutSession): void {
    if (this.asked || !session.startedAt) return;

    const hours = (Date.now() - new Date(session.startedAt).getTime()) / 3_600_000;
    if (hours < STALE_HOURS) return;
    this.asked = true;

    // Fin = la última serie; si no hay ninguna, un minuto después de empezar
    const end = session.lastSetAt ?? new Date(new Date(session.startedAt).getTime() + 60_000).toISOString();

    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '400px',
        data: {
          title: '¿Terminaste el entreno de ayer?',
          message: `Sigue en curso desde hace ${Math.floor(hours)} horas. Si lo terminas ahora, acabará a las ${new Date(end).toLocaleTimeString('es', { hour: '2-digit', minute: '2-digit' })}, cuando apuntaste la última serie.`,
          confirmText: 'Sí, terminarlo',
          destructive: false
        }
      })
      .afterClosed()
      .pipe(filter(confirmed => confirmed === true))
      .subscribe(() =>
        this.sessions.finish(session.id, { sessionRpe: null, notes: null, finishedAt: end }).subscribe({
          next: () => {
            this.session.set(null);
            this.snackBar.open('Entreno terminado', 'Ver resumen', { duration: 6000 })
              .onAction()
              .subscribe(() => void this.router.navigate(['/gym/sessions', session.id, 'summary']));
          },
          error: () => this.snackBar.open('No se pudo terminar el entreno.', 'Cerrar', { duration: 4000 })
        })
      );
  }
}
