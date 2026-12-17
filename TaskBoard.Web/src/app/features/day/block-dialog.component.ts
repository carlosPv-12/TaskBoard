import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Routine } from '../gym/models/routine.models';
import { Habit } from '../habits/habit.models';
import { Area, Task } from '../tasks/task.models';
import { BLOCK_KINDS, BlockKind, DayBlock, SaveBlockRequest } from './day.models';

export interface BlockDialogData {
  block?: DayBlock;
  areas: Area[];
  tasks: Task[];
  routines: Routine[];
  habits: Habit[];
  /** Hora propuesta para un bloque nuevo, "HH:mm". */
  start: string;
  end: string;
}

@Component({
  selector: 'app-block-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule
  ],
  template: `
    <h2 mat-dialog-title>{{ data.block ? 'Editar bloque' : 'Nuevo bloque' }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Título</mat-label>
          <input matInput formControlName="title" maxlength="200" />
          <mat-error>Pon un título</mat-error>
        </mat-form-field>

        <div class="times">
          <mat-form-field appearance="outline">
            <mat-label>Empieza</mat-label>
            <input matInput type="time" formControlName="start" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Acaba</mat-label>
            <input matInput type="time" formControlName="end" />
          </mat-form-field>
        </div>

        <mat-form-field appearance="outline">
          <mat-label>Tipo</mat-label>
          <mat-select formControlName="kind">
            @for (option of kinds; track option.value) {
              <mat-option [value]="option.value">{{ option.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        @if (kind() === 'Gym') {
          <mat-form-field appearance="outline">
            <mat-label>Rutina</mat-label>
            <mat-select formControlName="routineId">
              <mat-option [value]="null">Ninguna</mat-option>
              @for (routine of data.routines; track routine.id) {
                <mat-option [value]="routine.id">{{ routine.name }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        }

        @if (kind() === 'Habit') {
          <mat-form-field appearance="outline">
            <mat-label>Hábito</mat-label>
            <mat-select formControlName="habitId">
              <mat-option [value]="null">Ninguno</mat-option>
              @for (habit of data.habits; track habit.id) {
                <mat-option [value]="habit.id">{{ habit.name }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        }

        @if (kind() === 'Study' || kind() === 'Other') {
          <mat-form-field appearance="outline">
            <mat-label>Área</mat-label>
            <mat-select formControlName="areaId">
              <mat-option [value]="null">Sin área</mat-option>
              @for (area of data.areas; track area.id) {
                <mat-option [value]="area.id">{{ area.name }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Tarea</mat-label>
            <mat-select formControlName="taskItemId">
              <mat-option [value]="null">Ninguna</mat-option>
              @for (task of data.tasks; track task.id) {
                <mat-option [value]="task.id">{{ task.title }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>Detalle</mat-label>
          <textarea matInput formControlName="details" rows="3" maxlength="4000"></textarea>
        </mat-form-field>

        @if (badHours) {
          <p class="error" role="alert">La hora de fin debe ser posterior a la de inicio.</p>
        }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close type="button">Cancelar</button>
      <button mat-flat-button type="button" (click)="save()">Guardar</button>
    </mat-dialog-actions>
  `,
  styles: `
    form { display: flex; flex-direction: column; padding-top: 4px; }
    .times { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px; }
    .error { margin: 0; color: var(--mat-sys-error); }
  `
})
export class BlockDialogComponent {
  protected readonly data = inject<BlockDialogData>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<BlockDialogComponent, SaveBlockRequest>>(MatDialogRef);
  private readonly block = this.data.block;

  protected readonly kinds = BLOCK_KINDS;
  protected badHours = false;

  protected readonly form = inject(FormBuilder).nonNullable.group({
    title: [this.block?.title ?? '', Validators.required],
    start: [this.block?.start.slice(0, 5) ?? this.data.start, Validators.required],
    end: [this.block?.end.slice(0, 5) ?? this.data.end, Validators.required],
    kind: [this.block?.kind ?? ('Study' as BlockKind)],
    areaId: [this.block?.areaId ?? (null as number | null)],
    taskItemId: [this.block?.taskItemId ?? (null as number | null)],
    routineId: [this.block?.routineId ?? (null as number | null)],
    habitId: [this.block?.habitId ?? (null as number | null)],
    details: [this.block?.details ?? '']
  });

  protected readonly kind = toSignal(this.form.controls.kind.valueChanges, {
    initialValue: this.form.controls.kind.value
  });

  protected save(): void {
    const value = this.form.getRawValue();
    this.badHours = value.end <= value.start;
    if (this.form.invalid || !value.title.trim() || this.badHours) {
      this.form.markAllAsTouched();
      return;
    }

    const kind = value.kind;
    const free = kind === 'Study' || kind === 'Other';
    this.ref.close({
      title: value.title.trim(),
      start: value.start,
      end: value.end,
      kind,
      areaId: free ? value.areaId : null,
      taskItemId: free ? value.taskItemId : null,
      routineId: kind === 'Gym' ? value.routineId : null,
      habitId: kind === 'Habit' ? value.habitId : null,
      details: value.details.trim() || null
    });
  }
}
