import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';
import { concat, filter, of, switchMap } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { AuthService } from '../../core/auth/auth.service';
import { DayService } from '../day/day.service';
import { FinishedAnswer, FinishedDialogComponent } from './finished-dialog.component';
import { ActiveTimer, TimeService } from './time.service';

const SNOOZE_KEY = 'tb.snooze';
const SNOOZE_MINUTES = 15;

/**
 * Pregunta «¿Has terminado?» cuando el cronómetro alcanza lo previsto en su bloque, también al
 * volver a la app. Nunca marca nada sin respuesta.
 */
@Injectable({ providedIn: 'root' })
export class TimerWatchService {
  private readonly time = inject(TimeService);
  private readonly days = inject(DayService);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private asking = false;

  constructor() {
    setInterval(() => this.check(), 30_000);
    this.document.addEventListener('visibilitychange', () => {
      if (this.document.visibilityState === 'visible') this.check();
    });
    this.check();
  }

  private check(): void {
    if (this.asking || !this.auth.isAuthenticated() || this.document.visibilityState !== 'visible') return;

    this.time.active().subscribe({
      next: active => {
        if (active && this.isOver(active) && !this.asking) this.ask(active);
      },
      // Sin red: se volverá a mirar en la próxima vuelta
      error: () => undefined
    });
  }

  private isOver(active: ActiveTimer): boolean {
    if (active.blockId === null || active.plannedMinutes === null) return false;
    if (active.blockStatus === 'Done' || active.blockStatus === 'Skipped') return false;

    const seconds = active.closedSeconds + (Date.now() - Date.parse(active.startedAt)) / 1000;
    return seconds >= active.plannedMinutes * 60 && Date.now() >= this.snoozedUntil(active.blockId);
  }

  private ask(active: ActiveTimer): void {
    this.asking = true;
    const blockId = active.blockId!;

    this.dialog
      .open<FinishedDialogComponent, { title: string }, FinishedAnswer>(FinishedDialogComponent, {
        width: '380px',
        data: { title: active.title }
      })
      .afterClosed()
      .pipe(
        switchMap(answer => {
          if (answer === 'done' || answer === 'stop') {
            const status = answer === 'done' ? 'Done' : 'Skipped';
            return concat(this.time.stop(), this.days.setStatus(blockId, status)).pipe(filter((_, i) => i === 1));
          }
          // «15 min más», o se cerró sin contestar: se vuelve a preguntar más tarde
          this.snooze(blockId);
          return of(null);
        })
      )
      .subscribe({
        next: result => {
          this.asking = false;
          if (result) this.reload();
        },
        error: () => {
          this.asking = false;
          this.snackBar.open('No se pudo guardar. Vuelve a intentarlo.', 'Cerrar', { duration: 5000 });
        }
      });
  }

  /** Recarga la pantalla actual para que se vea el cambio. */
  private reload(): void {
    const url = this.router.url;
    void this.router
      .navigateByUrl('/settings', { skipLocationChange: true })
      .then(() => this.router.navigateByUrl(url));
  }

  private snoozedUntil(blockId: number): number {
    try {
      const saved = JSON.parse(localStorage.getItem(SNOOZE_KEY) ?? '{}');
      return saved.blockId === blockId ? saved.until : 0;
    } catch {
      return 0;
    }
  }

  private snooze(blockId: number): void {
    try {
      localStorage.setItem(SNOOZE_KEY, JSON.stringify({ blockId, until: Date.now() + SNOOZE_MINUTES * 60_000 }));
    } catch {
      // Sin almacenamiento: volverá a preguntar antes
    }
  }
}
