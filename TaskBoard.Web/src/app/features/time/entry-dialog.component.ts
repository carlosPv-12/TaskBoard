import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { madridTime, todayIso } from '../../shared/utils/local-date';
import { TimeEntry } from '../tasks/task.models';

export interface EntryDialogResult {
  start: string;
  end: string;
  note: string | null;
}

/** Apuntar o corregir un tramo de tiempo, en hora de Madrid. */
@Component({
  selector: 'app-entry-dialog',
  imports: [ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ data.entry ? 'Corregir tiempo' : 'Apuntar tiempo' }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Día</mat-label>
          <input matInput type="date" formControlName="date" />
        </mat-form-field>
        <div class="times">
          <mat-form-field appearance="outline">
            <mat-label>Desde</mat-label>
            <input matInput type="time" formControlName="from" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Hasta</mat-label>
            <input matInput type="time" formControlName="to" />
          </mat-form-field>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Nota</mat-label>
          <input matInput formControlName="note" maxlength="500" />
        </mat-form-field>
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
  `
})
export class EntryDialogComponent {
  protected readonly data = inject<{ entry?: TimeEntry }>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<EntryDialogComponent, EntryDialogResult>>(MatDialogRef);

  private readonly started = this.data.entry ? new Date(this.data.entry.startedAt) : null;
  private readonly stopped = this.data.entry?.stoppedAt ? new Date(this.data.entry.stoppedAt) : null;

  protected readonly form = inject(FormBuilder).nonNullable.group({
    date: [todayIso(this.started ?? new Date()), Validators.required],
    from: [this.started ? madridTime(this.started) : '', Validators.required],
    to: [this.stopped ? madridTime(this.stopped) : madridTime(), Validators.required],
    note: [this.data.entry?.note ?? '']
  });

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { date, from, to, note } = this.form.getRawValue();
    this.ref.close({ start: `${date}T${from}`, end: `${date}T${to}`, note: note.trim() || null });
  }
}
