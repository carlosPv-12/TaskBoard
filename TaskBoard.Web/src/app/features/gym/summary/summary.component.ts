import { Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { toObservable, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, of, switchMap, tap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { parseIsoDate } from '../../../shared/utils/local-date';
import { SessionSummary, SummaryRecord } from '../models/workout-session.models';
import { WorkoutSessionService } from '../services/workout-session.service';

const RECORD_TEXT: Record<SummaryRecord['kind'], string> = {
  E1rm: 'Mejor máximo estimado',
  MaxLoad: 'Más peso que nunca',
  RepsAtLoad: 'Más repeticiones con esa carga',
  MaxReps: 'Más repeticiones que nunca'
};

/** Resumen de un entreno terminado (también se abre desde el calendario). */
@Component({
  selector: 'app-session-summary',
  imports: [DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule],
  templateUrl: './summary.component.html',
  styleUrl: './summary.component.scss'
})
export class SessionSummaryComponent {
  private readonly sessions = inject(WorkoutSessionService);

  readonly id = input.required<string>();
  readonly summary = signal<SessionSummary | null>(null);
  readonly loading = signal(true);
  readonly error = signal(false);

  readonly date = computed(() => {
    const s = this.summary();
    return s ? parseIsoDate(s.date) : null;
  });
  readonly comparedDate = computed(() => {
    const s = this.summary();
    return s?.comparedWith ? parseIsoDate(s.comparedWith) : null;
  });
  readonly maxMuscleSets = computed(() => Math.max(1, ...(this.summary()?.muscles.map(m => m.sets) ?? [1])));

  constructor() {
    toObservable(this.id)
      .pipe(
        map(Number),
        tap(() => {
          this.loading.set(true);
          this.error.set(false);
        }),
        switchMap(id =>
          this.sessions.getSummary(id).pipe(
            catchError(() => {
              this.error.set(true);
              return of(null);
            })
          )
        ),
        takeUntilDestroyed()
      )
      .subscribe(summary => {
        this.summary.set(summary);
        this.loading.set(false);
      });
  }

  protected recordText(record: SummaryRecord): string {
    return RECORD_TEXT[record.kind];
  }

  protected recordValue(record: SummaryRecord): string {
    const n = (v: number) => v.toLocaleString('es', { maximumFractionDigits: 1 });
    switch (record.kind) {
      case 'RepsAtLoad':
        return `${n(record.value)} reps con ${n(record.atLoadKg ?? 0)} kg (antes ${n(record.previous)})`;
      case 'MaxReps':
        return `${n(record.value)} reps (antes ${n(record.previous)})`;
      default:
        return `${n(record.value)} kg (antes ${n(record.previous)})`;
    }
  }
}
