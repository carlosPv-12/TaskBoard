import { Component, ElementRef, LOCALE_ID, afterNextRender, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe, formatDate, formatNumber } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Observable, filter, forkJoin } from 'rxjs';
import { BaseChartDirective } from 'ng2-charts';
import { ChartConfiguration, ChartData } from 'chart.js';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { resolveCssColor } from '../../../shared/utils/css-color';
import { parseIsoDate } from '../../../shared/utils/local-date';
import { BodyMeasurement, BodySummary, FitnessGoal, Sex, UserProfile } from './body.models';
import { BodyService } from './body.service';
import {
  MeasurementDialogComponent,
  MeasurementDialogData,
  MeasurementDialogResult
} from './measurement-dialog.component';

/** Una tarjeta de número con su explicación de una línea. */
interface Metric {
  label: string;
  value: string;
  help: string;
}

/** Ajustes → Mi cuerpo: números calculados, curva de peso, historial y perfil. */
@Component({
  selector: 'app-body',
  imports: [
    DatePipe,
    DecimalPipe,
    ReactiveFormsModule,
    RouterLink,
    BaseChartDirective,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule
  ],
  templateUrl: './body.component.html',
  styleUrls: ['../settings-shared.scss', './body.component.scss']
})
export class BodyComponent {
  private readonly bodyService = inject(BodyService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly locale = inject(LOCALE_ID);
  private readonly fb = inject(FormBuilder);

  readonly loading = signal(true);
  readonly loadError = signal(false);
  readonly summary = signal<BodySummary | null>(null);
  readonly measurements = signal<BodyMeasurement[]>([]);
  private readonly colors = signal({ line: '#0071e3', soft: '#9ab', text: '#666', grid: '#ddd' });

  readonly profileForm = this.fb.group({
    sex: this.fb.control<Sex | null>(null),
    birthDate: this.fb.control<string | null>(null),
    heightCm: this.fb.control<number | null>(null, [Validators.min(100), Validators.max(250)]),
    activityLevel: this.fb.control<number | null>(null),
    goal: this.fb.control<FitnessGoal | null>(null)
  });

  readonly metrics = computed<Metric[]>(() => {
    const s = this.summary();
    if (!s) return [];

    const number = (value: number | null, digits: string, unit = '') =>
      value === null ? '—' : `${formatNumber(value, this.locale, digits)}${unit}`;
    const change = s.weightChangeKg;
    const fatSource =
      s.bodyFatSource === 'Scale'
        ? 'Dato de tu báscula'
        : s.bodyFatSource === 'Navy'
          ? 'Estimado con cintura y cuello'
          : 'Apunta cintura y cuello, o el dato de tu báscula';

    return [
      {
        label: 'Peso',
        value: number(s.weightKg, '1.0-1', ' kg'),
        help: s.weightDate ? `Última medición: ${this.day(s.weightDate)}` : 'Sin mediciones todavía'
      },
      {
        label: 'Cambio en 30 días',
        value: change === null ? '—' : `${change > 0 ? '+' : ''}${number(change, '1.0-1', ' kg')}`,
        help: s.weightChangeSince
          ? `Comparado con el ${this.day(s.weightChangeSince)}`
          : 'Hacen falta dos mediciones'
      },
      { label: 'Grasa corporal', value: number(s.bodyFatPct, '1.0-1', ' %'), help: fatSource },
      {
        label: 'Índice de masa corporal',
        value: number(s.bmi, '1.1-1'),
        help: 'Peso entre altura al cuadrado; no distingue músculo de grasa'
      },
      {
        label: 'Masa magra',
        value: number(s.leanMassKg, '1.0-1', ' kg'),
        help: 'Todo lo que no es grasa: músculo, hueso, agua y órganos'
      },
      {
        label: 'Índice de masa magra',
        value: number(s.ffmi, '1.1-1'),
        help: 'Cuánto músculo tienes para tu altura; 18-20 es lo habitual en hombres'
      },
      {
        label: 'Gasto en reposo',
        value: number(s.restingKcal, '1.0-0', ' kcal'),
        help: 'Lo que gastas al día sin moverte'
      },
      {
        label: 'Calorías de mantenimiento',
        value: number(s.maintenanceKcal, '1.0-0', ' kcal'),
        help: 'Comiendo esto al día, tu peso se mantiene'
      }
    ];
  });

  readonly profileIncomplete = computed(() => {
    const s = this.summary();
    return !!s && s.weightKg !== null && s.maintenanceKcal === null;
  });

  readonly chartData = computed<ChartData<'line'>>(() => {
    const trend = this.summary()?.weightTrend ?? [];
    const colors = this.colors();
    return {
      labels: trend.map(p => formatDate(parseIsoDate(p.date), 'd MMM', this.locale)),
      datasets: [
        {
          label: 'Media de 7 días',
          data: trend.map(p => p.average7),
          borderColor: colors.line,
          backgroundColor: colors.line,
          borderWidth: 3,
          pointRadius: 0,
          tension: 0.3
        },
        {
          label: 'Peso del día',
          data: trend.map(p => p.weightKg),
          borderColor: colors.soft,
          backgroundColor: colors.soft,
          pointRadius: 3,
          showLine: false
        }
      ]
    };
  });

  readonly chartOptions = computed<ChartConfiguration<'line'>['options']>(() => {
    const colors = this.colors();
    return {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { mode: 'index', intersect: false },
      plugins: { legend: { labels: { color: colors.text, boxWidth: 12 } } },
      scales: {
        x: { grid: { display: false }, ticks: { color: colors.text, maxTicksLimit: 6 } },
        y: { grid: { color: colors.grid }, border: { display: false }, ticks: { color: colors.text } }
      }
    };
  });

  constructor() {
    this.load();
    this.bodyService.getProfile().subscribe(profile => this.profileForm.reset(profile));

    afterNextRender(() => {
      const color = (variable: string, alpha = 1) => resolveCssColor(this.host.nativeElement, variable, alpha);
      this.colors.set({
        line: color('--tb-accent'),
        soft: color('--tb-ink-2', 0.5),
        text: color('--tb-ink-2'),
        grid: color('--tb-separator')
      });
    });
  }

  load(): void {
    this.loadError.set(false);
    forkJoin({
      summary: this.bodyService.getSummary(),
      measurements: this.bodyService.getMeasurements()
    }).subscribe({
      next: ({ summary, measurements }) => {
        this.summary.set(summary);
        this.measurements.set(measurements);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }

  openMeasurement(measurement: BodyMeasurement | null): void {
    this.dialog
      .open<MeasurementDialogComponent, MeasurementDialogData, MeasurementDialogResult>(
        MeasurementDialogComponent,
        { data: { measurement, lastWeightKg: this.summary()?.weightKg ?? null } }
      )
      .afterClosed()
      .subscribe(result => {
        if (!result) return;

        if (result === 'delete') {
          this.confirmDelete(measurement!);
        } else {
          this.run(
            measurement
              ? this.bodyService.updateMeasurement(measurement.id, result)
              : this.bodyService.addMeasurement(result)
          );
        }
      });
  }

  saveProfile(): void {
    if (this.profileForm.invalid) {
      this.profileForm.markAllAsTouched();
      return;
    }

    const profile = this.profileForm.getRawValue() as UserProfile;
    // Un <input type="date"> vacío da "", y el servidor espera null
    this.run(this.bodyService.saveProfile({ ...profile, birthDate: profile.birthDate || null }), 'Datos guardados');
  }

  private confirmDelete(measurement: BodyMeasurement): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '380px',
        data: {
          title: 'Borrar medidas',
          message: `Se borrarán las medidas del ${this.day(measurement.date)}.`,
          confirmText: 'Borrar',
          destructive: true
        }
      })
      .afterClosed()
      .pipe(filter(confirmed => confirmed === true))
      .subscribe(() => this.run(this.bodyService.deleteMeasurement(measurement.id)));
  }

  private day(iso: string): string {
    return formatDate(parseIsoDate(iso), "d 'de' MMMM", this.locale);
  }

  private run(request: Observable<unknown>, message?: string): void {
    request.subscribe({
      next: () => {
        if (message) this.snackBar.open(message, 'Vale', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) =>
        this.snackBar.open(
          error.error?.error ?? Object.values<string[]>(error.error?.errors ?? {})[0]?.[0] ?? 'No se pudo guardar.',
          'Cerrar',
          { duration: 5000 }
        )
    });
  }
}
