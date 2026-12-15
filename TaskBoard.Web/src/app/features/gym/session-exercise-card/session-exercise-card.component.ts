import { Component, LOCALE_ID, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DecimalPipe, formatNumber } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { targetText } from '../utils/target-text';
import { CreateWorkoutSetRequest, SessionExercise, WorkoutSet } from '../models/workout-session.models';

export type NewSetEvent = CreateWorkoutSetRequest;

/** Un ejercicio dentro del entreno: sus series y el formulario para registrar la siguiente. */
@Component({
  selector: 'app-session-exercise-card',
  imports: [
    ReactiveFormsModule,
    DecimalPipe,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatTooltipModule,
    DurationPipe
  ],
  templateUrl: './session-exercise-card.component.html',
  styleUrl: './session-exercise-card.component.scss'
})
export class SessionExerciseCardComponent {
  private readonly fb = inject(FormBuilder);
  private readonly locale = inject(LOCALE_ID);

  readonly item = input.required<SessionExercise>();
  readonly position = input.required<number>();
  readonly busy = input(false);
  readonly bodyWeightKg = input<number | null>(null);

  readonly addSet = output<NewSetEvent>();
  readonly deleteSet = output<number>();
  readonly remove = output<void>();

  readonly isTime = computed(() => this.item().exerciseType === 'Time');

  // ── Formularios (uno por tipo de ejercicio) ────────────
  readonly strengthForm = this.fb.group({
    weight: this.fb.control<number | null>(null, [Validators.min(-300), Validators.max(1000)]),
    reps: this.fb.control<number | null>(null, [Validators.required, Validators.min(1), Validators.max(100)])
  });

  readonly timeForm = this.fb.group({
    minutes: this.fb.control<number | null>(null, [Validators.min(0), Validators.max(1440)]),
    seconds: this.fb.control<number | null>(null, [Validators.min(0), Validators.max(59)]),
    distanceKm: this.fb.control<number | null>(null, [Validators.min(0), Validators.max(1000)]),
    weight: this.fb.control<number | null>(null, [Validators.min(0), Validators.max(1000)])
  });

  // ── Cómo se carga ───────────────────────────────────────
  readonly loadMode = computed(() => this.item().loadMode);

  readonly weightLabel = computed(() => {
    switch (this.loadMode()) {
      case 'PerHand':
        return 'Kg por mancuerna';
      case 'Bodyweight':
        return 'Lastre (kg)';
      default:
        return 'Peso (kg)';
    }
  });

  private readonly typedWeight = toSignal(this.strengthForm.controls.weight.valueChanges, { initialValue: null });

  /** Qué va a contar lo que estás escribiendo: "25 kg × 2 = 50 kg". */
  readonly loadHint = computed(() => {
    const weight = this.typedWeight();
    const format = (value: number) => formatNumber(value, this.locale, '1.0-2');

    if (this.loadMode() === 'PerHand') {
      if (weight === null) return null;
      return this.item().isUnilateral
        ? `${format(weight)} kg en cada lado`
        : `${format(weight)} kg × 2 = ${format(weight * 2)} kg`;
    }

    const bodyWeight = this.bodyWeightKg();
    if (this.loadMode() !== 'Bodyweight' || bodyWeight === null) return null;

    const factor = this.item().bodyweightFactor ?? 1;
    const base =
      factor === 1
        ? `Peso corporal (${format(bodyWeight)} kg)`
        : `${format(factor * 100)} % de tu peso (${format(bodyWeight * factor)} kg)`;

    if (!weight) return base;
    return weight > 0 ? `${base} + ${format(weight)} kg de lastre` : `${base} − ${format(-weight)} kg de ayuda`;
  });

  readonly target = computed(() => targetText(this.item()));

  /** Texto gris dentro del campo: el peso que toca probar hoy. */
  readonly weightPlaceholder = computed(() => {
    const suggested = this.item().suggestedWeight;
    return suggested === null || suggested === undefined ? '' : formatNumber(suggested, this.locale, '1.0-2');
  });

  readonly repsPlaceholder = computed(() => this.item().suggestedReps?.toString() ?? '');

  readonly needsBodyWeight = computed(() => this.loadMode() === 'Bodyweight' && this.bodyWeightKg() === null);

  /** Peso o negativo sin permiso: se avisa en vez de enviar. */
  readonly weightError = signal(false);

  /** Se intentó guardar una serie de tiempo sin duración. */
  readonly timeError = signal(false);

  // ── Resúmenes ───────────────────────────────────────────
  readonly totalVolume = computed(() => this.item().sets.reduce((sum, s) => sum + s.volumeKg, 0));
  readonly totalReps = computed(() => this.item().sets.reduce((sum, s) => sum + (s.reps ?? 0), 0));
  readonly totalSeconds = computed(() => this.item().sets.reduce((sum, s) => sum + (s.durationSeconds ?? 0), 0));
  readonly totalDistance = computed(() => this.item().sets.reduce((sum, s) => sum + (s.distanceKm ?? 0), 0));

  /** Columnas opcionales de la tabla de tiempo: solo aparecen si alguna serie las usa. */
  readonly showDistance = computed(() => this.item().sets.some(s => (s.distanceKm ?? 0) > 0));
  readonly showWeight = computed(() => this.item().sets.some(s => (s.weight ?? 0) > 0));

  /**
   * Mejor serie (solo con 2+ series):
   *  - fuerza: más peso y, a igualdad, más repeticiones;
   *  - tiempo: más duración y, a igualdad, más distancia.
   */
  readonly bestSetId = computed(() => {
    const sets = this.item().sets;
    if (sets.length < 2) return null;

    const better = this.isTime()
      ? (a: WorkoutSet, b: WorkoutSet) =>
          (a.durationSeconds ?? 0) > (b.durationSeconds ?? 0) ||
          ((a.durationSeconds ?? 0) === (b.durationSeconds ?? 0) && (a.distanceKm ?? 0) > (b.distanceKm ?? 0))
      : (a: WorkoutSet, b: WorkoutSet) => {
          const loadA = a.effectiveLoadKg ?? a.weight ?? 0;
          const loadB = b.effectiveLoadKg ?? b.weight ?? 0;
          return loadA > loadB || (loadA === loadB && (a.reps ?? 0) > (b.reps ?? 0));
        };

    return sets.reduce((best, s) => (better(s, best) ? s : best)).id;
  });

  constructor() {
    // Cada vez que cambian las series, el formulario se rellena con la última:
    // en el gimnasio lo normal es repetir la serie o cambiar solo una cifra.
    effect(() => {
      const last = this.item().sets.at(-1);
      const isTime = this.isTime();
      if (!last) return;

      untracked(() => {
        if (isTime) {
          const total = last.durationSeconds ?? 0;
          this.timeForm.patchValue({
            minutes: Math.floor(total / 60),
            seconds: total % 60,
            distanceKm: last.distanceKm,
            weight: last.weight
          });
        } else {
          this.strengthForm.patchValue({ weight: last.weight, reps: last.reps });
        }
      });
    });
  }

  submit(): void {
    if (this.isTime()) {
      this.submitTime();
    } else {
      this.submitStrength();
    }
  }

  private submitStrength(): void {
    if (this.strengthForm.invalid) {
      this.strengthForm.markAllAsTouched();
      return;
    }
    const { weight, reps } = this.strengthForm.getRawValue();
    const mode = this.loadMode();

    // Con peso corporal, dejarlo vacío es "sin lastre"; negativo solo ahí (ayuda de la máquina)
    const missing = weight === null && (mode === 'External' || mode === 'PerHand');
    const negative = weight !== null && weight < 0 && mode !== 'Bodyweight';
    this.weightError.set(missing || negative);
    if (missing || negative) return;

    this.addSet.emit({ weight: mode === 'RepsOnly' ? null : (weight ?? 0), reps: reps! });
  }

  private submitTime(): void {
    const { minutes, seconds, distanceKm, weight } = this.timeForm.getRawValue();
    const durationSeconds = (minutes ?? 0) * 60 + (seconds ?? 0);

    this.timeError.set(durationSeconds <= 0);
    if (this.timeForm.invalid || durationSeconds <= 0) {
      this.timeForm.markAllAsTouched();
      return;
    }

    this.addSet.emit({
      durationSeconds,
      // 0 en distancia o peso = "no lo indico"
      distanceKm: distanceKm ? distanceKm : null,
      weight: weight ? weight : null
    });
  }
}
