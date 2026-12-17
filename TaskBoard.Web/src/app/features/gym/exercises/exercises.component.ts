import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { filter, finalize, forkJoin, map, switchMap, tap } from 'rxjs';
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
import { ClassifyDialogComponent } from '../classify-dialog/classify-dialog.component';
import { ExerciseDialogComponent, ExerciseDialogData } from '../exercise-dialog/exercise-dialog.component';
import {
  Exercise,
  ExerciseClassification,
  ExerciseOverview,
  LOAD_MODES,
  UpdateExerciseRequest
} from '../models/exercise.models';
import { ExerciseService } from '../services/exercise.service';

/** Gimnasio → Ejercicios: el catálogo, con su última marca y el acceso al progreso. */
@Component({
  selector: 'app-exercises',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressBarModule
  ],
  templateUrl: './exercises.component.html',
  styleUrl: './exercises.component.scss'
})
export class ExercisesComponent {
  private readonly service = inject(ExerciseService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);

  readonly exercises = signal<Exercise[]>([]);
  readonly overview = signal<ReadonlyMap<number, ExerciseOverview>>(new Map());
  readonly loading = signal(true);
  readonly failed = signal(false);
  readonly busyId = signal<number | null>(null);
  readonly search = signal('');

  /** Agrupado por músculo y filtrado por la búsqueda (sin tildes). */
  readonly groups = computed(() => {
    const q = normalizeText(this.search());
    const groups = new Map<string, Exercise[]>();
    for (const exercise of [...this.exercises()].sort((a, b) => a.name.localeCompare(b.name, 'es'))) {
      if (q && !normalizeText(exercise.name).includes(q) && !normalizeText(exercise.muscleGroup).includes(q)) continue;
      groups.set(exercise.muscleGroup, [...(groups.get(exercise.muscleGroup) ?? []), exercise]);
    }
    return [...groups.entries()]
      .sort(([a], [b]) => a.localeCompare(b, 'es'))
      .map(([group, exercises]) => ({ group, exercises }));
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.failed.set(false);
    forkJoin({ exercises: this.service.getAll(), overview: this.service.overview() }).subscribe({
      next: ({ exercises, overview }) => {
        this.exercises.set(exercises);
        this.overview.set(new Map(overview.map(o => [o.exerciseId, o])));
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      }
    });
  }

  protected muscles(exercise: Exercise): string {
    return [exercise.muscleGroup, ...exercise.secondaryMuscleGroups].join(' · ');
  }

  protected loadLabel(exercise: Exercise): string {
    if (exercise.type === 'Time') return 'Por tiempo';
    const label = LOAD_MODES.find(m => m.value === exercise.loadMode)?.label ?? '';
    return exercise.isUnilateral ? `${label}, por lado` : label;
  }

  protected mark(info: ExerciseOverview): string {
    const parts: string[] = [];
    if (info.lastWeight !== null) parts.push(`${info.lastWeight} kg`);
    if (info.lastReps !== null) parts.push(parts.length ? `× ${info.lastReps}` : `${info.lastReps} reps`);
    if (info.lastSeconds !== null) {
      const seconds = String(info.lastSeconds % 60).padStart(2, '0');
      parts.push(`${Math.floor(info.lastSeconds / 60)}:${seconds}`);
    }
    return parts.join(' ');
  }

  protected openProgress(exercise: Exercise): void {
    void this.router.navigate(
      [exercise.type === 'Time' ? '/gym/progress/time' : '/gym/progress'],
      { queryParams: exercise.type === 'Time' ? { exercise: exercise.id } : { tab: 'exercise', exercise: exercise.id } }
    );
  }

  protected create(): void {
    this.dialog
      .open<ExerciseDialogComponent, ExerciseDialogData, UpdateExerciseRequest>(ExerciseDialogComponent, {
        width: '440px',
        data: { otherNames: this.exercises().map(e => e.name), initialName: this.search().trim() }
      })
      .afterClosed()
      .pipe(
        filter((request): request is UpdateExerciseRequest => request !== undefined),
        switchMap(request => this.service.create(request))
      )
      .subscribe({
        next: exercise => {
          this.exercises.update(list => [...list, exercise]);
          this.search.set('');
          this.notify(`«${exercise.name}» creado`);
        },
        error: (error: HttpErrorResponse) => this.notify(error.error?.error ?? 'No se pudo crear el ejercicio.')
      });
  }

  /** Propone cómo se carga cada ejercicio sin revisar; solo se guarda si se confirma. */
  protected classify(): void {
    this.service.autoClassify(true).subscribe({
      next: changes => {
        if (changes.length === 0) {
          this.notify('No hay ejercicios que clasificar.');
          return;
        }
        this.dialog
          .open<ClassifyDialogComponent, ExerciseClassification[], boolean>(ClassifyDialogComponent, {
            width: '460px',
            data: changes
          })
          .afterClosed()
          .pipe(
            filter(confirmed => confirmed === true),
            switchMap(() => this.service.autoClassify(false))
          )
          .subscribe({
            next: applied => {
              this.notify(`${applied.length} ejercicios clasificados`);
              this.load();
            },
            error: () => this.notify('No se pudo clasificar.')
          });
      },
      error: () => this.notify('No se pudo clasificar.')
    });
  }

  protected edit(exercise: Exercise): void {
    const otherNames = this.exercises()
      .filter(e => e.id !== exercise.id)
      .map(e => e.name);

    this.dialog
      .open<ExerciseDialogComponent, ExerciseDialogData, UpdateExerciseRequest>(ExerciseDialogComponent, {
        width: '440px',
        data: { exercise, otherNames }
      })
      .afterClosed()
      .pipe(
        filter((request): request is UpdateExerciseRequest => request !== undefined),
        tap(() => this.busyId.set(exercise.id)),
        switchMap(request => this.service.update(exercise.id, request).pipe(map(() => request))),
        finalize(() => this.busyId.set(null))
      )
      .subscribe({
        next: request => {
          this.exercises.update(list => list.map(e => (e.id === exercise.id ? { ...e, ...request } : e)));
          this.notify('Ejercicio actualizado');
        },
        error: (error: HttpErrorResponse) =>
          this.notify(error.error?.error ?? 'No se pudo actualizar el ejercicio.')
      });
  }

  protected remove(exercise: Exercise): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '420px',
        data: {
          title: 'Eliminar ejercicio',
          message: `Se eliminará "${exercise.name}" del catálogo. No se puede eliminar si ya forma parte de alguna rutina o entreno.`,
          confirmText: 'Eliminar',
          destructive: true
        }
      })
      .afterClosed()
      .pipe(
        filter(confirmed => confirmed === true),
        tap(() => this.busyId.set(exercise.id)),
        switchMap(() => this.service.delete(exercise.id)),
        finalize(() => this.busyId.set(null))
      )
      .subscribe({
        next: () => {
          this.exercises.update(list => list.filter(e => e.id !== exercise.id));
          this.notify('Ejercicio eliminado');
        },
        error: (error: HttpErrorResponse) =>
          this.notify(error.error?.error ?? 'No se pudo eliminar el ejercicio.')
      });
  }

  private notify(message: string): void {
    this.snackBar.open(message, 'Cerrar', { duration: 5000 });
  }
}
