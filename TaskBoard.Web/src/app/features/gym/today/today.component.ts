import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { finalize, forkJoin } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { parseIsoDate, todayIso } from '../../../shared/utils/local-date';
import { Routine } from '../models/routine.models';
import { WorkoutSession } from '../models/workout-session.models';
import { RoutineService } from '../services/routine.service';
import { ActiveSessionService } from '../services/active-session.service';
import { WorkoutSessionService } from '../services/workout-session.service';
import { WEEKDAY_NAMES, isoWeekday } from '../utils/target-text';

/** Pestaña "Entreno": qué toca hoy y un botón para empezar. */
@Component({
  selector: 'app-today',
  imports: [DatePipe, RouterLink, MatButtonModule, MatIconModule, MatMenuModule, MatProgressBarModule],
  templateUrl: './today.component.html',
  styleUrl: './today.component.scss'
})
export class TodayComponent {
  private readonly routineService = inject(RoutineService);
  private readonly sessionService = inject(WorkoutSessionService);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);
  private readonly activeSession = inject(ActiveSessionService);

  readonly today = new Date();
  readonly weekday = isoWeekday(this.today);
  readonly weekdayName = WEEKDAY_NAMES[this.weekday];

  readonly loading = signal(true);
  readonly loadError = signal(false);
  readonly starting = signal(false);
  readonly routines = signal<Routine[]>([]);
  readonly sessions = signal<WorkoutSession[]>([]);

  private readonly active = computed(() => this.routines().filter(r => !r.isArchived));

  /** Rutinas que tocan hoy (puede haber más de una). */
  readonly todays = computed(() => this.active().filter(r => r.dayOfWeek === this.weekday));

  /** La siguiente rutina con día fijo, contando desde mañana. */
  readonly next = computed(() => {
    const withDay = this.active().filter(r => r.dayOfWeek !== null && r.dayOfWeek !== this.weekday);
    const distance = (r: Routine) => (((r.dayOfWeek ?? 0) - this.weekday + 7) % 7) || 7;
    return withDay.sort((a, b) => distance(a) - distance(b))[0] ?? null;
  });

  readonly nextDayName = computed(() => WEEKDAY_NAMES[this.next()?.dayOfWeek ?? 0]);

  readonly last = computed(() => this.sessions()[0] ?? null);
  readonly lastDate = computed(() => (this.last() ? parseIsoDate(this.last()!.date) : null));

  readonly sortedRoutines = computed(() =>
    [...this.active()].sort((a, b) => a.name.localeCompare(b.name, 'es'))
  );

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(false);

    forkJoin({
      routines: this.routineService.getAll(),
      sessions: this.sessionService.getAll(),
      active: this.sessionService.getActive()
    }).subscribe({
      next: ({ routines, sessions, active }) => {
        // Con un entreno en curso, esta pestaña abre ese entreno
        if (active) {
          this.activeSession.set(active);
          void this.router.navigate(['/gym/sessions', active.id], { replaceUrl: true });
          return;
        }
        this.routines.set(routines);
        this.sessions.set(sessions);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }

  start(routine: Routine | null): void {
    this.starting.set(true);
    this.sessionService
      .start({ date: todayIso(), routineIds: routine ? [routine.id] : [] })
      .pipe(finalize(() => this.starting.set(false)))
      .subscribe({
        next: session => {
          this.activeSession.set(session);
          void this.router.navigate(['/gym/sessions', session.id]);
        },
        error: (error: HttpErrorResponse) => {
          // Ya había uno en curso: se abre ese
          if (error.status === 409 && error.error?.activeSessionId) {
            void this.router.navigate(['/gym/sessions', error.error.activeSessionId]);
            return;
          }
          this.snackBar.open(error.error?.error ?? 'No se pudo empezar el entreno.', 'Cerrar', { duration: 4000 });
        }
      });
  }
}
