import { Component, computed, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { FormBuilder, FormGroupDirective, ReactiveFormsModule, Validators } from '@angular/forms';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDragPlaceholder, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { normalizeText } from '../../../shared/utils/normalize-text';
import { Exercise } from '../models/exercise.models';
import { CreateRoutineRequest, Routine } from '../models/routine.models';
import { EMPTY_TARGET, ROUTINE_COLORS, RoutineTarget, WEEKDAY_NAMES } from '../utils/target-text';

/** Un ejercicio de la rutina con su objetivo. */
interface BuilderItem {
  exercise: Exercise;
  target: RoutineTarget;
}

type NumericTarget = Exclude<keyof RoutineTarget, 'notes'>;

@Component({
  selector: 'app-routine-builder',
  imports: [
    ReactiveFormsModule,
    CdkDropList,
    CdkDrag,
    CdkDragHandle,
    CdkDragPlaceholder,
    MatAutocompleteModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule
  ],
  templateUrl: './routine-builder.component.html',
  styleUrl: './routine-builder.component.scss'
})
export class RoutineBuilderComponent {
  private readonly fb = inject(FormBuilder);
  private readonly formDir = viewChild.required(FormGroupDirective);

  readonly exercises = input.required<Exercise[]>();
  readonly saving = input(false);
  /** Rutina que se está editando; null = modo "Nueva rutina". */
  readonly editing = input<Routine | null>(null);
  readonly save = output<CreateRoutineRequest>();
  readonly cancelEdit = output<void>();
  /** Se pide crear un ejercicio con ese nombre; el padre lo añade con append(). */
  readonly createExercise = output<string>();

  protected readonly weekdays = WEEKDAY_NAMES.slice(1).map((name, i) => ({ value: i + 1, name }));
  protected readonly colors = ROUTINE_COLORS;

  readonly form = this.fb.group({
    name: this.fb.nonNullable.control('', [Validators.required, Validators.minLength(3)]),
    dayOfWeek: this.fb.control<number | null>(null),
    description: this.fb.control<string | null>(null),
    color: this.fb.control<string | null>(null)
  });

  readonly selected = signal<BuilderItem[]>([]);
  readonly query = signal('');
  readonly submitted = signal(false);

  /** Ejercicios que aún no están en la rutina y coinciden con la búsqueda. */
  readonly available = computed(() => {
    const chosen = new Set(this.selected().map(i => i.exercise.id));
    const q = normalizeText(this.query());
    return this.exercises().filter(
      e =>
        !chosen.has(e.id) &&
        (!q || normalizeText(e.name).includes(q) || normalizeText(e.muscleGroup).includes(q))
    );
  });

  constructor() {
    // Al pulsar "Editar" en una rutina, el formulario se rellena con sus datos actuales
    effect(() => {
      const routine = this.editing();
      if (!routine) return;

      untracked(() => {
        const catalog = new Map(this.exercises().map(e => [e.id, e]));
        this.form.reset({
          name: routine.name,
          dayOfWeek: routine.dayOfWeek,
          description: routine.description,
          color: routine.color
        });
        this.selected.set(
          routine.exercises.map(item => ({
            exercise: catalog.get(item.exerciseId) ?? {
              id: item.exerciseId,
              name: item.exerciseName,
              muscleGroup: '',
              type: item.exerciseType,
              loadMode: 'External' as const,
              bodyweightFactor: null,
              isUnilateral: false,
              secondaryMuscleGroups: []
            },
            target: {
              targetSets: item.targetSets,
              targetRepsMin: item.targetRepsMin,
              targetRepsMax: item.targetRepsMax,
              targetRir: item.targetRir,
              targetSeconds: item.targetSeconds,
              restSeconds: item.restSeconds,
              notes: item.notes,
              supersetGroup: item.supersetGroup
            }
          }))
        );
        this.query.set('');
        this.submitted.set(false);
      });
    });
  }

  add(event: MatAutocompleteSelectedEvent, input: HTMLInputElement): void {
    const exercise = event.option.value as Exercise | null;
    if (exercise) this.append(exercise);
    else this.createExercise.emit(this.query().trim());
    this.query.set('');
    input.value = '';
  }

  append(exercise: Exercise): void {
    this.selected.update(list => [...list, { exercise, target: { ...EMPTY_TARGET } }]);
  }

  removeAt(index: number): void {
    this.selected.update(list => list.filter((_, i) => i !== index));
  }

  setNumber(index: number, field: NumericTarget, raw: string): void {
    const value = raw === '' ? null : Number(raw);
    this.selected.update(list =>
      list.map((item, i) => (i === index ? { ...item, target: { ...item.target, [field]: value } } : item))
    );
  }

  setNotes(index: number, notes: string): void {
    this.selected.update(list =>
      list.map((item, i) => (i === index ? { ...item, target: { ...item.target, notes: notes || null } } : item))
    );
  }

  drop(event: CdkDragDrop<BuilderItem[]>): void {
    this.selected.update(list => {
      const copy = [...list]; // moveItemInArray muta: se trabaja sobre una copia
      moveItemInArray(copy, event.previousIndex, event.currentIndex);
      return copy;
    });
  }

  submit(): void {
    this.submitted.set(true);
    const { name, dayOfWeek, description, color } = this.form.getRawValue();

    const badRange = this.selected().some(
      i => i.target.targetRepsMin && i.target.targetRepsMax && i.target.targetRepsMin > i.target.targetRepsMax
    );

    if (this.form.invalid || name.trim().length < 3 || this.selected().length === 0 || badRange) {
      this.form.markAllAsTouched();
      return;
    }

    this.save.emit({
      name: name.trim(),
      exerciseIds: this.selected().map(i => i.exercise.id),
      targets: this.selected().map(i => i.target),
      dayOfWeek,
      description: description?.trim() || null,
      color
    });
  }

  /** Lo llama el padre cuando el backend confirma que la rutina se guardó. */
  reset(): void {
    this.formDir().resetForm();
    this.selected.set([]);
    this.query.set('');
    this.submitted.set(false);
  }
}
