import { Component, LOCALE_ID, computed, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DecimalPipe, formatNumber } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule, MatMenuTrigger } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { targetText } from '../utils/target-text';
import { CreateWorkoutSetRequest, SessionExercise, WorkoutSet } from '../models/workout-session.models';
import { doneSummary, exerciseState, reachedTarget } from '../utils/exercise-progress';
import { RestTimerService } from '../services/rest-timer.service';
import { StopwatchService } from '../services/stopwatch.service';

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
  protected readonly sw = inject(StopwatchService);
  private readonly rest = inject(RestTimerService);

  readonly item = input.required<SessionExercise>();
  readonly position = input.required<number>();
  readonly busy = input(false);
  readonly bodyWeightKg = input<number | null>(null);
  /** Entreno en curso: solo ahí se pueden terminar, saltar o reabrir ejercicios. */
  readonly live = input(false);
  /** El padre dice que este ejercicio está desplegado (el actual o uno que se abrió a mano). */
  readonly open = input(true);

  readonly addSet = output<NewSetEvent>();
  readonly deleteSet = output<number>();
  readonly remove = output<void>();
  readonly finish = output<void>();
  readonly skip = output<void>();
  readonly reopen = output<void>();
  readonly toggle = output<void>();
  readonly edit = output<void>();
  readonly replace = output<void>();
  private readonly moreMenu = viewChild(MatMenuTrigger);

  readonly state = computed(() => exerciseState(this.item()));
  /** Terminado o saltado, en un entreno en curso: la tarjeta se pliega. */
  readonly closed = computed(() => this.live() && this.item().status !== 'Pending');
  /** Se ha tocado la tarjeta plegada para ver «Reabrir». */
  readonly peek = signal(false);
  /** Con el cronómetro en marcha no se pliega nunca. */
  readonly expanded = computed(() => !this.live() || (!this.closed() && (this.open() || !!this.running())));
  readonly tappable = computed(() => true);
  readonly doneText = computed(() => doneSummary(this.item()));
  /** Llegó a las series de la rutina: se propone terminar (nunca se termina solo). */
  readonly suggestFinish = computed(() => reachedTarget(this.item()));

  readonly isTime = computed(() => this.item().exerciseType === 'Time');

  // ── Cronómetro de las series de tiempo ──────────────────
  /** Cuenta atrás hasta el objetivo de la rutina (si lo hay) en vez de contar hacia arriba. */
  readonly useCountdown = signal(true);
  /** Este ejercicio es el que tiene el cronómetro en marcha. */
  readonly running = computed(() => {
    const a = this.sw.active();
    return a && a.itemId === this.item().id ? a : null;
  });
  /** Hay un cronómetro en marcha, pero de otro ejercicio. */
  readonly otherRunning = computed(() => !!this.sw.active() && !this.running());
  /** Tras guardar el primer lado de un ejercicio unilateral: ofrece el otro. */
  readonly pendingSide = signal<2 | null>(null);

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
    // Cuenta atrás cumplida: se guarda sola con el tiempo objetivo (también si la app estaba en segundo plano
    // y se acaba de abrir). Guarda la hora de inicio, no un contador, así que no se pierde nada.
    effect(() => {
      const run = this.running();
      if (run?.countdown && this.sw.remainingSeconds() === 0) {
        untracked(() => this.finishStopwatch(run.countdown!));
      }
    });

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

  headerTap(): void {
    if (this.closed()) this.peek.update(v => !v);
    else if (!this.expanded()) this.toggle.emit();
    else this.moreMenu()?.openMenu(); // tocar el nombre de un ejercicio abierto: editar o cambiar por otro
  }

  startStopwatch(side: 1 | 2 = 1): void {
    const target = this.item().targetSeconds;
    this.rest.stop(); // empezar la serie termina el descanso
    this.pendingSide.set(null);
    this.sw.start({
      itemId: this.item().id,
      exerciseName: this.item().exerciseName,
      countdown: this.useCountdown() && target ? target : null,
      side
    });
  }

  /** Para el cronómetro y guarda la serie con el tiempo medido. */
  stopStopwatch(): void {
    const run = this.running();
    if (!run) return;
    this.finishStopwatch(this.sw.stop(), run.side);
  }

  private finishStopwatch(seconds: number, side?: 1 | 2): void {
    const run = this.running();
    const currentSide = side ?? run?.side ?? 1;
    if (run) this.sw.discard();
    this.addSet.emit({ durationSeconds: seconds, distanceKm: null, weight: null });
    // Plancha lateral y similares: tras el primer lado se ofrece el otro
    this.pendingSide.set(this.item().isUnilateral && currentSide === 1 ? 2 : null);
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
