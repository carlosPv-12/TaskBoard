import { Component, WritableSignal, computed, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, filter, finalize, forkJoin, map, of, switchMap, tap } from 'rxjs';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { normalizeText } from '../../../shared/utils/normalize-text';
import { parseIsoDate } from '../../../shared/utils/local-date';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { ExerciseDialogComponent, ExerciseDialogData } from '../exercise-dialog/exercise-dialog.component';
import { ReplaceExerciseData, ReplaceExerciseDialogComponent } from '../replace-exercise-dialog/replace-exercise-dialog.component';
import { FinishDialogComponent } from '../finish-dialog/finish-dialog.component';
import { RestControlsComponent } from '../rest-controls/rest-controls.component';
import { ActiveSessionService } from '../services/active-session.service';
import { todayIso } from '../../../shared/utils/local-date';
import { DayPromptsService } from '../../day/day-prompts.service';
import { RestTimerService } from '../services/rest-timer.service';
import { FinishSessionRequest } from '../models/workout-session.models';
import { NewSetEvent, SessionExerciseCardComponent } from '../session-exercise-card/session-exercise-card.component';
import { ExerciseService } from '../services/exercise.service';
import { RoutineService } from '../services/routine.service';
import { WorkoutSessionService } from '../services/workout-session.service';
import { Exercise } from '../models/exercise.models';
import { Routine } from '../models/routine.models';
import { ExerciseStatus, SessionExercise, WorkoutSession } from '../models/workout-session.models';
import { UpdateExerciseRequest } from '../models/exercise.models';
import { GymSettingsService } from '../services/gym-settings.service';
import { exerciseState, sessionProgress } from '../utils/exercise-progress';

@Component({
  selector: 'app-session-detail',
  imports: [
    ReactiveFormsModule,
    DatePipe,
    DecimalPipe,
    RouterLink,
    MatAutocompleteModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressBarModule,
    DurationPipe,
    SessionExerciseCardComponent,
    RestControlsComponent
  ],
  templateUrl: './session-detail.component.html',
  styleUrl: './session-detail.component.scss'
})
export class SessionDetailComponent {
  private readonly sessionService = inject(WorkoutSessionService);
  private readonly exerciseService = inject(ExerciseService);
  private readonly routineService = inject(RoutineService);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly fb = inject(FormBuilder);
  protected readonly active = inject(ActiveSessionService);
  private readonly dayPrompts = inject(DayPromptsService);
  protected readonly rest = inject(RestTimerService);
  private readonly gymSettings = inject(GymSettingsService);

  /** Llega desde la URL (/gym/sessions/:id) gracias a withComponentInputBinding(). */
  readonly id = input.required<string>();

  // ── Estado ──────────────────────────────────────────────
  readonly session = signal<WorkoutSession | null>(null);
  readonly catalog = signal<Exercise[]>([]);
  readonly routines = signal<Routine[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly busyIds = signal<ReadonlySet<number>>(new Set());
  readonly addingExercise = signal(false);
  readonly addingRoutine = signal(false);
  readonly savingDuration = signal(false);
  readonly deleting = signal(false);
  readonly finishing = signal(false);
  readonly query = signal('');
  /** Ejercicios pendientes que se han abierto a mano (el actual siempre está abierto). */
  readonly openIds = signal<ReadonlySet<number>>(new Set());

  readonly durationForm = this.fb.group({
    durationMinutes: this.fb.control<number | null>(null, [Validators.min(1), Validators.max(600)])
  });

  // ── Estado derivado ────────────────────────────────────
  readonly dateObj = computed(() => {
    const s = this.session();
    return s ? parseIsoDate(s.date) : null;
  });

  readonly summary = computed(() => {
    const exercises = this.session()?.exercises ?? [];
    const sets = exercises.flatMap(e => e.sets);
    return {
      exercises: exercises.length,
      sets: sets.length,
      volume: sets.reduce((sum, s) => sum + s.volumeKg, 0),
      seconds: sets.reduce((sum, s) => sum + (s.durationSeconds ?? 0), 0)
    };
  });

  /** «Ejercicio 3 de 8 · quedan 5»; solo en un entreno en curso. */
  readonly progress = computed(() => (this.session()?.status === 'InProgress' ? sessionProgress(this.session()) : null));

  /** Rutinas que aún no están en este entreno, para el menú "Añadir rutina". */
  readonly availableRoutines = computed(() => {
    const inSession = new Set(this.session()?.routines.map(r => r.id) ?? []);
    return this.routines()
      .filter(r => !inSession.has(r.id))
      .sort((a, b) => a.name.localeCompare(b.name, 'es'));
  });

  /** Catálogo menos los ejercicios que ya están en el entreno, filtrado por la búsqueda. */
  readonly availableExercises = computed(() => {
    const inSession = new Set(this.session()?.exercises.map(e => e.exerciseId) ?? []);
    const q = normalizeText(this.query());
    return this.catalog()
      .filter(e => !inSession.has(e.id))
      .filter(e => !q || normalizeText(e.name).includes(q) || normalizeText(e.muscleGroup).includes(q))
      .sort((a, b) => a.name.localeCompare(b.name, 'es'));
  });

  constructor() {
    // El descanso por defecto (Ajustes → Entreno); sin conexión vale la copia guardada
    this.gymSettings.get().subscribe({ error: () => undefined });

    // La barra fija «Entreno en curso» enseña el mismo progreso: se mantiene al día con lo que se hace aquí
    effect(() => {
      const current = this.session();
      if (current?.status === 'InProgress') this.active.set(current);
    });

    // Si el id de la URL cambia (navegar de un entreno a otro), se recarga
    toObservable(this.id)
      .pipe(
        map(Number),
        tap(() => {
          this.loading.set(true);
          this.loadError.set(null);
        }),
        switchMap(id =>
          forkJoin({
            session: this.sessionService.getById(id),
            catalog: this.exerciseService.getAll(),
            routines: this.routineService.getAll()
          }).pipe(
            catchError((error: HttpErrorResponse) => {
              this.loadError.set(
                error.status === 404 ? 'Este entreno no existe o no es tuyo.' : 'No se pudo cargar el entreno.'
              );
              return of(null);
            })
          )
        ),
        takeUntilDestroyed()
      )
      .subscribe(result => {
        if (result) {
          this.session.set(result.session);
          if (result.session.status === 'InProgress') this.active.set(result.session);
          this.catalog.set(result.catalog);
          this.routines.set(result.routines);
          this.durationForm.reset({ durationMinutes: result.session.durationMinutes });
        }
        this.loading.set(false);
      });
  }

  // ── Sesión ──────────────────────────────────────────────
  saveDuration(): void {
    const session = this.session();
    if (!session || this.durationForm.invalid) return;

    const durationMinutes = this.durationForm.controls.durationMinutes.value;
    this.savingDuration.set(true);

    this.sessionService
      .update(session.id, { durationMinutes })
      .pipe(finalize(() => this.savingDuration.set(false)))
      .subscribe({
        next: () => {
          this.session.update(s => (s ? { ...s, durationMinutes } : s));
          this.durationForm.markAsPristine();
          this.notify('Duración guardada');
        },
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo guardar la duración.'))
      });
  }

  /** Pregunta la dureza, termina el entreno y abre el resumen. */
  finish(): void {
    const session = this.session();
    if (!session) return;

    const left = sessionProgress(session)?.open ?? 0;
    const sure$: Observable<unknown> =
      left === 0
        ? of(true)
        : this.dialog
            .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
              width: '420px',
              data: {
                title: `Te quedan ${left} ${left === 1 ? 'ejercicio' : 'ejercicios'}`,
                message: this.leftMessage(session),
                confirmText: 'Terminar igualmente',
                destructive: false
              }
            })
            .afterClosed()
            .pipe(filter(confirmed => confirmed === true));

    sure$
      .pipe(
        switchMap(() =>
          this.dialog
            .open<FinishDialogComponent, null, FinishSessionRequest>(FinishDialogComponent, { width: '440px' })
            .afterClosed()
        ),
        filter((request): request is FinishSessionRequest => request !== undefined),
        tap(() => this.finishing.set(true)),
        switchMap(request => this.sessionService.finish(session.id, request)),
        finalize(() => this.finishing.set(false))
      )
      .subscribe({
        next: summary => {
          this.rest.stop();
          this.active.set(null);
          if (summary === null) {
            // Sin conexión: queda en el móvil y se envía solo; el resumen llegará después
            this.notify('Entreno guardado en el móvil. Se enviará al volver la conexión.');
            void this.router.navigate(['/gym']);
            return;
          }
          void this.router.navigate(['/gym/sessions', session.id, 'summary']);
          if (session.date === todayIso()) this.dayPrompts.afterWorkout(session.routines.map(r => r.id));
        },
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo terminar el entreno.'))
      });
  }

  deleteSession(): void {
    const session = this.session();
    if (!session) return;

    this.confirm(
      'Eliminar entreno',
      'Se eliminará este entreno con todos sus ejercicios y series. Esta acción no se puede deshacer.'
    )
      .pipe(
        tap(() => this.deleting.set(true)),
        switchMap(() => this.sessionService.delete(session.id)),
        finalize(() => this.deleting.set(false))
      )
      .subscribe({
        next: () => {
          this.notify('Entreno eliminado');
          this.router.navigate(['/gym/calendar']);
        },
        error: () => this.notify('No se pudo eliminar el entreno.')
      });
  }

  // ── Rutinas ─────────────────────────────────────────────
  /** Suma los ejercicios de otra rutina al final del entreno. */
  addRoutine(routine: Routine): void {
    const session = this.session();
    if (!session) return;

    this.addingRoutine.set(true);
    this.sessionService
      .addRoutine(session.id, routine.id)
      .pipe(finalize(() => this.addingRoutine.set(false)))
      .subscribe({
        next: updated => {
          this.session.set(updated);
          this.notify(`Rutina "${routine.name}" añadida: ${routine.exercises.length} ejercicios más`);
        },
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo añadir la rutina.'))
      });
  }

  // ── Ejercicios ──────────────────────────────────────────
  addExercise(event: MatAutocompleteSelectedEvent, input: HTMLInputElement): void {
    const session = this.session();
    const exercise = event.option.value as Exercise;
    input.value = '';
    this.query.set('');
    if (!session) return;

    this.addingExercise.set(true);
    this.sessionService
      .addExercise(session.id, { exerciseId: exercise.id })
      .pipe(finalize(() => this.addingExercise.set(false)))
      .subscribe({
        next: added => this.session.update(s => (s ? { ...s, exercises: [...s.exercises, added] } : s)),
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo añadir el ejercicio.'))
      });
  }

  removeExercise(item: SessionExercise): void {
    const session = this.session();
    if (!session) return;

    // Solo se pide confirmación si hay series que se perderían
    const confirmed$: Observable<unknown> =
      item.sets.length > 0
        ? this.confirm(
            'Quitar ejercicio',
            `Se quitará "${item.exerciseName}" del entreno junto con sus ${item.sets.length} series.`
          )
        : of(true);

    confirmed$
      .pipe(
        tap(() => this.setIn(this.busyIds, item.id, true)),
        switchMap(() => this.sessionService.removeExercise(session.id, item.id)),
        finalize(() => this.setIn(this.busyIds, item.id, false))
      )
      .subscribe({
        next: () =>
          this.session.update(s => (s ? { ...s, exercises: s.exercises.filter(e => e.id !== item.id) } : s)),
        error: () => this.notify('No se pudo quitar el ejercicio.')
      });
  }

  // ── Editar o cambiar un ejercicio ───────────────────────
  /** Edita el ejercicio del catálogo (nombre, grupo, tipo de carga...): cambia también en todos los entrenos. */
  editExercise(item: SessionExercise): void {
    const exercise = this.catalog().find(e => e.id === item.exerciseId);
    if (!exercise) {
      this.notify('Sin conexión no se puede editar este ejercicio.');
      return;
    }
    const otherNames = this.catalog().filter(e => e.id !== exercise.id).map(e => e.name);

    this.dialog
      .open<ExerciseDialogComponent, ExerciseDialogData, UpdateExerciseRequest>(ExerciseDialogComponent, {
        width: '440px',
        data: { exercise, otherNames }
      })
      .afterClosed()
      .pipe(
        filter((request): request is UpdateExerciseRequest => request !== undefined),
        switchMap(request => this.exerciseService.update(exercise.id, request).pipe(map(() => request)))
      )
      .subscribe({
        next: request => {
          this.catalog.update(list => list.map(e => (e.id === exercise.id ? { ...e, ...request } : e)));
          this.session.update(s =>
            s
              ? {
                  ...s,
                  exercises: s.exercises.map(e =>
                    e.exerciseId === exercise.id
                      ? {
                          ...e,
                          exerciseName: request.name,
                          exerciseType: request.type,
                          loadMode: request.loadMode ?? e.loadMode,
                          bodyweightFactor: request.bodyweightFactor ?? null,
                          isUnilateral: request.isUnilateral ?? e.isUnilateral
                        }
                      : e
                  )
                }
              : s
          );
          this.notify('Ejercicio actualizado');
        },
        error: (error: HttpErrorResponse) =>
          this.notify(
            error.status === 0 ? 'Sin conexión: no se puede editar el ejercicio ahora.' : this.apiError(error, 'No se pudo actualizar el ejercicio.')
          )
      });
  }

  /** «Cambiar por otro»: la máquina está ocupada o no existe en tu gimnasio. */
  replaceExercise(item: SessionExercise): void {
    const session = this.session();
    if (!session) return;

    const inSession = new Set(session.exercises.map(e => e.exerciseId));
    const current = this.catalog().find(e => e.id === item.exerciseId);

    this.dialog
      .open<ReplaceExerciseDialogComponent, ReplaceExerciseData, Exercise>(ReplaceExerciseDialogComponent, {
        width: '440px',
        data: { name: item.exerciseName, muscleGroup: current?.muscleGroup ?? null, options: this.catalog().filter(e => !inSession.has(e.id)) }
      })
      .afterClosed()
      .pipe(
        filter((chosen): chosen is Exercise => !!chosen),
        tap(() => this.setIn(this.busyIds, item.id, true)),
        switchMap(chosen => this.sessionService.replaceExercise(session.id, item.id, chosen.id)),
        finalize(() => this.setIn(this.busyIds, item.id, false))
      )
      .subscribe({
        next: updated => {
          this.updateExercise(item.id, () => updated);
          this.notify(`Cambiado por «${updated.exerciseName}»`);
        },
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo cambiar el ejercicio.'))
      });
  }

  // ── Estado de cada ejercicio ────────────────────────────
  /** Un ejercicio pendiente se muestra desplegado si es el actual o si se abrió a mano. */
  isOpen(item: SessionExercise): boolean {
    return this.progress()?.currentId === item.id || this.openIds().has(item.id);
  }

  toggleOpen(item: SessionExercise): void {
    this.setIn(this.openIds, item.id, !this.openIds().has(item.id));
  }

  finishExercise(item: SessionExercise): void {
    this.setStatus(item, 'Done');
  }

  skipExercise(item: SessionExercise): void {
    this.setStatus(item, 'Skipped');
  }

  reopenExercise(item: SessionExercise): void {
    // Reabierto, se queda desplegado aunque no sea el primero pendiente
    this.setIn(this.openIds, item.id, true);
    this.setStatus(item, 'Pending');
  }

  private setStatus(item: SessionExercise, status: ExerciseStatus): void {
    const session = this.session();
    if (!session) return;

    this.setIn(this.busyIds, item.id, true);
    this.sessionService
      .setExerciseStatus(session.id, item.id, status)
      .pipe(finalize(() => this.setIn(this.busyIds, item.id, false)))
      .subscribe({
        next: updated => {
          this.updateExercise(item.id, e => ({ ...e, status: updated.status, completedAt: updated.completedAt }));
          if (status !== 'Pending') {
            this.setIn(this.openIds, item.id, false);
            this.rest.stop();
            this.scrollToCurrent();
          }
        },
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo cambiar el ejercicio.'))
      });
  }

  /** El siguiente ejercicio pendiente se abre solo: se lleva a la vista. */
  private scrollToCurrent(): void {
    const id = this.progress()?.currentId;
    if (id === null || id === undefined) return;
    setTimeout(() => document.getElementById(`exercise-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 60);
  }

  private leftMessage(session: WorkoutSession): string {
    const partial = session.exercises.filter(e => exerciseState(e) === 'partial').map(e => e.exerciseName);
    const untouched = session.exercises.filter(e => exerciseState(e) === 'pending').length;
    const parts: string[] = [];
    if (partial.length > 0) parts.push(`A medias: ${partial.join(', ')}.`);
    if (untouched > 0) parts.push(`Sin empezar: ${untouched}.`);
    return `${parts.join(' ')} ¿Terminar igualmente?`;
  }

  // ── Series ──────────────────────────────────────────────
  addSet(item: SessionExercise, newSet: NewSetEvent): void {
    const session = this.session();
    if (!session) return;

    this.setIn(this.busyIds, item.id, true);
    this.sessionService
      .addSet(session.id, item.id, newSet)
      .pipe(finalize(() => this.setIn(this.busyIds, item.id, false)))
      .subscribe({
        next: set => {
          this.updateExercise(item.id, e => ({ ...e, sets: [...e.sets, set] }));
          // Descanso del objetivo de la rutina: solo en entrenos en curso
          const rest = this.gymSettings.restFor(item);
          if (rest > 0 && this.session()?.status === 'InProgress') {
            this.rest.start(rest, item.exerciseName);
          }
        },
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo registrar la serie.'))
      });
  }

  deleteSet(item: SessionExercise, setId: number): void {
    const session = this.session();
    if (!session) return;

    this.setIn(this.busyIds, item.id, true);
    this.sessionService
      .deleteSet(session.id, item.id, setId)
      .pipe(finalize(() => this.setIn(this.busyIds, item.id, false)))
      .subscribe({
        // El backend renumera; aquí se replica para no tener que recargar
        next: () =>
          this.updateExercise(item.id, e => ({
            ...e,
            sets: e.sets.filter(s => s.id !== setId).map((s, i) => ({ ...s, setNumber: i + 1 }))
          })),
        error: () => this.notify('No se pudo borrar la serie.')
      });
  }

  // ── Utilidades privadas ─────────────────────────────────
  /** Sustituye un ejercicio de la sesión por su versión actualizada (inmutable). */
  private updateExercise(sessionExerciseId: number, change: (e: SessionExercise) => SessionExercise): void {
    this.session.update(s =>
      s ? { ...s, exercises: s.exercises.map(e => (e.id === sessionExerciseId ? change(e) : e)) } : s
    );
  }

  /** Abre el diálogo de confirmación y emite solo si el usuario acepta. */
  private confirm(title: string, message: string): Observable<boolean> {
    return this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '420px',
        data: { title, message, confirmText: 'Eliminar', destructive: true }
      })
      .afterClosed()
      .pipe(filter((confirmed): confirmed is boolean => confirmed === true));
  }

  private setIn(target: WritableSignal<ReadonlySet<number>>, id: number, active: boolean): void {
    target.update(current => {
      const next = new Set(current);
      if (active) {
        next.add(id);
      } else {
        next.delete(id);
      }
      return next;
    });
  }

  private apiError(error: HttpErrorResponse, fallback: string): string {
    return error.error?.error ?? error.error?.title ?? fallback;
  }

  private notify(message: string): void {
    this.snackBar.open(message, 'Cerrar', { duration: 4000 });
  }
}