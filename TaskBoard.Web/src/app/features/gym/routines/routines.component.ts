import { Component, WritableSignal, computed, inject, signal, viewChild } from '@angular/core';

import { HttpErrorResponse } from '@angular/common/http';
import { Observable, filter, finalize, forkJoin, switchMap, tap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { ExerciseDialogComponent, ExerciseDialogData } from '../exercise-dialog/exercise-dialog.component';
import { WEEKDAY_NAMES, targetText } from '../utils/target-text';
import { RoutineBuilderComponent } from '../routine-builder/routine-builder.component';
import { ExerciseService } from '../services/exercise.service';
import { RoutineService } from '../services/routine.service';
import { Exercise, UpdateExerciseRequest } from '../models/exercise.models';
import { CreateRoutineRequest, Routine } from '../models/routine.models';

@Component({
  selector: 'app-routines',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatProgressBarModule,
    RoutineBuilderComponent
  ],
  templateUrl: './routines.component.html',
  styleUrl: './routines.component.scss'
})
export class RoutinesComponent {
  private readonly exerciseService = inject(ExerciseService);
  private readonly routineService = inject(RoutineService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  private readonly builder = viewChild.required(RoutineBuilderComponent);

  // ── Estado ──────────────────────────────────────────────
  readonly exercises = signal<Exercise[]>([]);
  readonly routines = signal<Routine[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly savingRoutine = signal(false);
  readonly deletingRoutineIds = signal<ReadonlySet<number>>(new Set());
  /** Rutina abierta en el constructor para editarla (null = creando una nueva). */
  readonly editingRoutine = signal<Routine | null>(null);

  readonly sortedExercises = computed(() =>
    [...this.exercises()].sort((a, b) => a.name.localeCompare(b.name, 'es'))
  );

  /** Las archivadas se ocultan salvo que se pida verlas. */
  readonly showArchived = signal(false);
  readonly archivedCount = computed(() => this.routines().filter(r => r.isArchived).length);

  readonly sortedRoutines = computed(() =>
    [...this.routines()]
      .filter(r => this.showArchived() || !r.isArchived)
      .sort((a, b) => b.createdAt.localeCompare(a.createdAt))
  );

  protected readonly targetText = targetText;
  protected readonly dayName = (day: number | null) => (day ? WEEKDAY_NAMES[day] : null);

  constructor() {
    this.load();
  }

  // ── Carga ───────────────────────────────────────────────
  load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    forkJoin({
      exercises: this.exerciseService.getAll(),
      routines: this.routineService.getAll()
    }).subscribe({
      next: ({ exercises, routines }) => {
        this.exercises.set(exercises);
        this.routines.set(routines);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set('No se pudo cargar el catálogo.');
        this.loading.set(false);
      }
    });
  }

  /** Crear un ejercicio desde el editor de rutinas, sin salir de la pantalla. */
  createExercise(name: string): void {
    this.dialog
      .open<ExerciseDialogComponent, ExerciseDialogData, UpdateExerciseRequest>(ExerciseDialogComponent, {
        width: '440px',
        data: { otherNames: this.exercises().map(e => e.name), initialName: name }
      })
      .afterClosed()
      .pipe(
        filter((request): request is UpdateExerciseRequest => request !== undefined),
        switchMap(request => this.exerciseService.create(request))
      )
      .subscribe({
        next: exercise => {
          this.exercises.update(list => [...list, exercise]);
          this.builder().append(exercise);
        },
        error: (error: HttpErrorResponse) => this.notify(this.apiError(error, 'No se pudo crear el ejercicio.'))
      });
  }

  // ── Rutinas ─────────────────────────────────────────────
  /** Crea una rutina nueva o guarda los cambios de la que se está editando. */
  saveRoutine(request: CreateRoutineRequest): void {
    const editing = this.editingRoutine();
    const request$: Observable<Routine> = editing
      ? this.routineService.update(editing.id, request)
      : this.routineService.create(request);

    this.savingRoutine.set(true);
    request$.pipe(finalize(() => this.savingRoutine.set(false))).subscribe({
      next: routine => {
        if (editing) {
          this.routines.update(list => list.map(r => (r.id === routine.id ? routine : r)));
          this.notify(`Rutina "${routine.name}" actualizada`);
        } else {
          this.routines.update(list => [routine, ...list]);
          this.notify(`Rutina "${routine.name}" creada`);
        }
        this.editingRoutine.set(null);
        this.builder().reset(); // solo se limpia si el backend confirmó
      },
      error: (error: HttpErrorResponse) =>
        this.notify(this.apiError(error, editing ? 'No se pudo guardar la rutina.' : 'No se pudo crear la rutina.'))
    });
  }

  editRoutine(routine: Routine): void {
    this.editingRoutine.set(routine);
    // El constructor está encima de la lista: se lleva la vista hasta él
    document.querySelector('app-routine-builder')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  cancelEditRoutine(): void {
    this.editingRoutine.set(null);
    this.builder().reset();
  }

  setArchived(routine: Routine, archived: boolean): void {
    this.setIn(this.deletingRoutineIds, routine.id, true);
    this.routineService
      .archive(routine.id, archived)
      .pipe(finalize(() => this.setIn(this.deletingRoutineIds, routine.id, false)))
      .subscribe({
        next: updated => {
          this.routines.update(list => list.map(r => (r.id === updated.id ? updated : r)));
          this.notify(archived ? `"${routine.name}" archivada` : `"${routine.name}" recuperada`);
        },
        error: () => this.notify('No se pudo cambiar la rutina.')
      });
  }

  deleteRoutine(routine: Routine): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '420px',
        data: {
          title: 'Eliminar rutina',
          message: `Se eliminará la plantilla "${routine.name}". Los entrenos ya registrados no se ven afectados.`,
          confirmText: 'Eliminar',
          destructive: true
        }
      })
      .afterClosed()
      .pipe(
        filter(confirmed => confirmed === true),
        tap(() => this.setIn(this.deletingRoutineIds, routine.id, true)),
        switchMap(() => this.routineService.delete(routine.id)),
        finalize(() => this.setIn(this.deletingRoutineIds, routine.id, false))
      )
      .subscribe({
        next: () => {
          this.routines.update(list => list.filter(r => r.id !== routine.id));
          this.notify('Rutina eliminada');
        },
        error: (error: HttpErrorResponse) =>
          this.notify(
            error.status === 409
              ? 'Esta rutina ya se usó en entrenos y no se puede eliminar. Puedes archivarla.'
              : 'No se pudo eliminar la rutina.',
            6000
          )
      });
  }

  // ── Utilidades privadas ─────────────────────────────────
  /** Añade o quita un id de un Set guardado en una signal (siempre con un Set nuevo). */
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

  private notify(message: string, duration = 4000): void {
    this.snackBar.open(message, 'Cerrar', { duration });
  }
}