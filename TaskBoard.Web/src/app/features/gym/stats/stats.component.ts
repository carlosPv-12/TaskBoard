import { Component, ElementRef, LOCALE_ID, afterNextRender, computed, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe, formatDate } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { catchError, of, switchMap, tap } from 'rxjs';
import { BaseChartDirective } from 'ng2-charts';
import { ChartConfiguration, ChartData } from 'chart.js';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { parseIsoDate } from '../../../shared/utils/local-date';
import { Exercise } from '../models/exercise.models';
import { ExerciseService } from '../services/exercise.service';
import { BodyStats, ExerciseStats, MuscleStats, OverviewStats } from './stats.models';
import { GymStatsService } from './stats.service';

type Tab = 'overview' | 'exercise' | 'muscles' | 'body';

const TABS: { value: Tab; label: string }[] = [
  { value: 'overview', label: 'Resumen' },
  { value: 'exercise', label: 'Ejercicio' },
  { value: 'muscles', label: 'Músculos' },
  { value: 'body', label: 'Cuerpo' }
];

const STATUS_TEXT = { low: 'Pocas series', ok: 'En rango', high: 'Demasiadas' } as const;

/** Progreso del gimnasio: cuatro pestañas alimentadas por /api/gym/stats. */
@Component({
  selector: 'app-gym-stats',
  imports: [
    DatePipe, DecimalPipe, RouterLink, BaseChartDirective,
    MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule
  ],
  templateUrl: './stats.component.html',
  styleUrl: './stats.component.scss'
})
export class GymStatsComponent {
  private readonly stats = inject(GymStatsService);
  private readonly exerciseService = inject(ExerciseService);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly locale = inject(LOCALE_ID);

  /** ?tab=muscles&exercise=3 */
  readonly tab = input<string>();
  readonly exercise = input<string>();

  protected readonly tabs = TABS;
  protected readonly statusText = STATUS_TEXT;

  readonly currentTab = computed<Tab>(() => (TABS.find(t => t.value === this.tab())?.value ?? 'overview'));
  readonly exerciseId = computed(() => {
    const id = Number(this.exercise());
    return Number.isInteger(id) && id > 0 ? id : null;
  });

  readonly overview = signal<OverviewStats | null>(null);
  readonly exerciseStats = signal<ExerciseStats | null>(null);
  readonly muscleStats = signal<MuscleStats | null>(null);
  readonly bodyStats = signal<BodyStats | null>(null);
  readonly catalog = signal<Exercise[]>([]);
  readonly loading = signal(true);
  readonly failed = signal(false);
  readonly palette = signal({ line: '#005cbb', fill: 'rgba(0,92,187,.12)', text: '#44474e', grid: '#e0e2ec' });

  /** Solo de fuerza: las de tiempo (plancha, cinta) siguen en su pantalla de siempre. */
  readonly strengthExercises = computed(() =>
    [...this.catalog()].filter(e => e.type !== 'Time').sort((a, b) => a.name.localeCompare(b.name, 'es'))
  );
  readonly groups = computed(() => {
    const map = new Map<string, Exercise[]>();
    for (const e of this.strengthExercises()) map.set(e.muscleGroup, [...(map.get(e.muscleGroup) ?? []), e]);
    return [...map.entries()].sort(([a], [b]) => a.localeCompare(b, 'es')).map(([group, exercises]) => ({ group, exercises }));
  });

  // ── Resumen: calendario de calor (53 semanas × 7 días, lunes arriba) ──
  readonly heat = computed(() => {
    const data = this.overview();
    if (!data) return [];
    const counts = new Map(data.heatmap.map(d => [d.date, d.sessions]));
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const monday = new Date(today);
    monday.setDate(today.getDate() - ((today.getDay() + 6) % 7) - 52 * 7);
    const weeks: { date: string; sessions: number; future: boolean }[][] = [];
    for (let w = 0; w < 53; w++) {
      const column = [];
      for (let d = 0; d < 7; d++) {
        const day = new Date(monday);
        day.setDate(monday.getDate() + w * 7 + d);
        const iso = `${day.getFullYear()}-${String(day.getMonth() + 1).padStart(2, '0')}-${String(day.getDate()).padStart(2, '0')}`;
        column.push({ date: iso, sessions: counts.get(iso) ?? 0, future: day > today });
      }
      weeks.push(column);
    }
    return weeks;
  });

  readonly thisWeek = computed(() => this.overview()?.weeks.at(-1)?.sessions ?? 0);

  readonly volumeChart = computed<ChartData<'bar'>>(() => {
    const weeks = this.overview()?.weeks ?? [];
    const c = this.palette();
    return {
      labels: weeks.map(w => formatDate(parseIsoDate(w.weekStart), 'd MMM', this.locale)),
      datasets: [{ label: 'Volumen efectivo (kg)', data: weeks.map(w => w.volumeKg), backgroundColor: c.line, borderRadius: 6 }]
    };
  });

  readonly barOptions = computed<ChartConfiguration<'bar'>['options']>(() => {
    const c = this.palette();
    return {
      responsive: true,
      maintainAspectRatio: false,
      plugins: { legend: { display: false } },
      scales: {
        x: { grid: { display: false }, ticks: { color: c.text, maxRotation: 0, autoSkip: true } },
        y: { beginAtZero: true, grid: { color: c.grid }, border: { display: false }, ticks: { color: c.text } }
      }
    };
  });

  // ── Ejercicio ──
  readonly exerciseChart = computed<ChartData<'line'>>(() => {
    const e = this.exerciseStats();
    const c = this.palette();
    const points = e?.points ?? [];
    const reps = e?.repsMode ?? false;
    return {
      labels: points.map(p => formatDate(parseIsoDate(p.date), 'd MMM', this.locale)),
      datasets: [{
        label: reps ? 'Máx. repeticiones' : '1RM estimado (kg)',
        data: points.map(p => (reps ? p.maxReps : p.oneRepMaxKg)),
        borderColor: c.line, backgroundColor: c.fill, pointBackgroundColor: c.line,
        pointRadius: 4, borderWidth: 3, tension: 0.3, fill: true, spanGaps: true
      }]
    };
  });

  readonly lineOptions = computed<ChartConfiguration<'line'>['options']>(() => {
    const c = this.palette();
    return {
      responsive: true,
      maintainAspectRatio: false,
      plugins: { legend: { display: false } },
      scales: {
        x: { grid: { display: false }, ticks: { color: c.text } },
        y: { grid: { color: c.grid }, border: { display: false }, ticks: { color: c.text } }
      }
    };
  });

  /** Escala de 0 a 1,5 × la banda alta para que la franja 10-20 se vea. */
  protected readonly scaleMax = computed(() => {
    const m = this.muscleStats();
    const top = Math.max(m?.bandMax ?? 20, ...(m?.muscles.map(x => x.lastWeekSets) ?? [0]));
    return top * 1.15;
  });

  protected readonly tabLabel = computed(() => TABS.find(t => t.value === this.currentTab())?.label ?? '');

  constructor() {
    this.exerciseService.getAll().subscribe({ next: list => this.catalog.set(list) });

    // Cada pestaña (o ejercicio) pide solo lo suyo
    toObservable(computed(() => `${this.currentTab()}|${this.exerciseId()}`))
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.failed.set(false);
        }),
        switchMap(key => {
          const [tab, id] = key.split('|');
          const fail = () => {
            this.failed.set(true);
            return of(null);
          };
          switch (tab) {
            case 'exercise':
              return id === 'null'
                ? of(null)
                : this.stats.exercise(Number(id)).pipe(tap(r => this.exerciseStats.set(r)), catchError(fail));
            case 'muscles':
              return this.stats.muscles().pipe(tap(r => this.muscleStats.set(r)), catchError(fail));
            case 'body':
              return this.stats.body().pipe(tap(r => this.bodyStats.set(r)), catchError(fail));
            default:
              return this.stats.overview(12).pipe(tap(r => this.overview.set(r)), catchError(fail));
          }
        }),
        takeUntilDestroyed()
      )
      .subscribe(() => this.loading.set(false));

    // Chart.js no entiende var(--...): se leen los colores reales del tema
    afterNextRender(() =>
      this.palette.set({
        line: this.cssColor('--mat-sys-primary'),
        fill: this.cssColor('--mat-sys-primary', 0.12),
        text: this.cssColor('--mat-sys-on-surface-variant'),
        grid: this.cssColor('--mat-sys-outline-variant')
      })
    );
  }

  go(tab: Tab): void {
    void this.router.navigate([], { queryParams: { tab, exercise: this.exerciseId() }, queryParamsHandling: 'merge' });
  }

  selectExercise(id: number): void {
    void this.router.navigate([], { queryParams: { tab: 'exercise', exercise: id } });
  }

  /** "80 kg × 5" / "10 kg de lastre × 8" según lo que apuntaste. */
  protected setText(s: { weight: number | null; loadKg: number | null; reps: number | null }, mode: string): string {
    const n = (v: number) => v.toLocaleString('es', { maximumFractionDigits: 1 });
    if (s.reps === null) return '—';
    if (mode === 'RepsOnly' || s.weight === null) return `${s.reps} reps`;
    if (mode === 'Bodyweight') return `${s.weight > 0 ? `+${n(s.weight)} kg` : s.weight < 0 ? `${n(s.weight)} kg` : 'sin lastre'} × ${s.reps}`;
    if (mode === 'PerHand') return `${n(s.weight)} kg c/u × ${s.reps}`;
    return `${n(s.weight)} kg × ${s.reps}`;
  }

  protected weekWidth(sets: number): number {
    return Math.min(100, (sets / this.scaleMax()) * 100);
  }

  protected bandLeft(): number {
    return ((this.muscleStats()?.bandMin ?? 10) / this.scaleMax()) * 100;
  }

  protected bandWidth(): number {
    const m = this.muscleStats();
    return (((m?.bandMax ?? 20) - (m?.bandMin ?? 10)) / this.scaleMax()) * 100;
  }

  private cssColor(variable: string, alpha = 1): string {
    const probe = document.createElement('span');
    probe.style.color = `var(${variable})`;
    probe.style.display = 'none';
    this.host.nativeElement.appendChild(probe);
    const rgb = getComputedStyle(probe).color;
    probe.remove();
    return alpha === 1 ? rgb : rgb.replace('rgb(', 'rgba(').replace(')', `, ${alpha})`);
  }
}
