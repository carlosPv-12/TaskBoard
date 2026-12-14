import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { todayIso } from '../../../shared/utils/local-date';
import { BodyMeasurement, SaveMeasurementRequest } from './body.models';

export interface MeasurementDialogData {
  /** Null al apuntar unas medidas nuevas. */
  measurement: BodyMeasurement | null;
  /** Último peso apuntado, para tenerlo de partida. */
  lastWeightKg: number | null;
}

export type MeasurementDialogResult = SaveMeasurementRequest | 'delete';

@Component({
  selector: 'app-measurement-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './measurement-dialog.component.html',
  styleUrl: './measurement-dialog.component.scss'
})
export class MeasurementDialogComponent {
  protected readonly data = inject<MeasurementDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef =
    inject<MatDialogRef<MeasurementDialogComponent, MeasurementDialogResult>>(MatDialogRef);
  private readonly fb = inject(FormBuilder);

  protected readonly today = todayIso();

  private range(min: number, max: number) {
    return [Validators.min(min), Validators.max(max)];
  }

  private readonly initial = this.data.measurement;

  readonly form = this.fb.group({
    date: [this.initial?.date ?? this.today, Validators.required],
    weightKg: [
      this.initial?.weightKg ?? this.data.lastWeightKg,
      [Validators.required, ...this.range(30, 300)]
    ],
    waistCm: [this.initial?.waistCm ?? null, this.range(40, 250)],
    neckCm: [this.initial?.neckCm ?? null, this.range(20, 80)],
    hipCm: [this.initial?.hipCm ?? null, this.range(50, 250)],
    bodyFatPct: [this.initial?.bodyFatPct ?? null, this.range(2, 70)],
    notes: [this.initial?.notes ?? '']
  });

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    this.dialogRef.close({
      date: value.date!,
      weightKg: value.weightKg!,
      waistCm: value.waistCm,
      neckCm: value.neckCm,
      hipCm: value.hipCm,
      bodyFatPct: value.bodyFatPct,
      notes: value.notes?.trim() || null
    });
  }

  remove(): void {
    this.dialogRef.close('delete');
  }
}
