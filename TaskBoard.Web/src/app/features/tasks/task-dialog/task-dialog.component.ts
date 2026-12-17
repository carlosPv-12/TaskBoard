import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Area, CreateTaskRequest, PROGRESS_MODES, ProgressMode, TASK_KINDS, Task, TaskKind } from '../task.models';
import { toRequest } from '../task-time';

export interface TaskDialogData {
  areas: Area[];
  /** Si viene, se edita; si no, se crea. */
  task?: Task;
  areaId?: number | null;
}

/** Al crear, primero se elige el tipo y después aparecen solo sus campos. */
@Component({
  selector: 'app-task-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule
  ],
  templateUrl: './task-dialog.component.html',
  styleUrl: './task-dialog.component.scss'
})
export class TaskDialogComponent {
  protected readonly data = inject<TaskDialogData>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<TaskDialogComponent, CreateTaskRequest>>(MatDialogRef);
  private readonly task = this.data.task;

  protected readonly kinds = TASK_KINDS;
  protected readonly modes = PROGRESS_MODES;
  protected readonly kind = signal<TaskKind | null>(this.task?.kind ?? null);

  protected readonly form = inject(FormBuilder).group({
    title: [this.task?.title ?? '', [Validators.required, Validators.minLength(3)]],
    areaId: [this.task?.areaId ?? this.data.areaId ?? null],
    hours: [
      this.task?.targetMinutes ? this.task.targetMinutes / 60 : null,
      [Validators.min(0.5), Validators.max(10000)]
    ],
    dueDate: [this.task?.dueDate ?? ''],
    url: [this.task?.url ?? '', Validators.pattern(/^\s*(https?:\/\/\S+)?\s*$/)],
    description: [this.task?.description ?? '', Validators.maxLength(2000)],
    progressMode: [(this.task?.progressMode ?? null) as ProgressMode | null]
  });

  protected save(): void {
    const value = this.form.getRawValue();
    const kind = this.kind();
    const title = value.title?.trim() ?? '';
    if (!kind || this.form.invalid || title.length < 3) {
      this.form.markAllAsTouched();
      return;
    }

    const long = kind !== 'Simple';
    this.ref.close({
      ...(this.task ? toRequest(this.task) : {}),
      title,
      kind,
      areaId: value.areaId,
      dueDate: value.dueDate || null,
      description: value.description?.trim() || null,
      url: long ? value.url?.trim() || null : (this.task?.url ?? null),
      targetMinutes: long
        ? value.hours
          ? Math.round(value.hours * 60)
          : null
        : (this.task?.targetMinutes ?? null),
      progressMode: value.progressMode ?? undefined
    });
  }
}
