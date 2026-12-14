import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ExerciseClassification, LOAD_MODES } from '../models/exercise.models';

/** Vista previa de la clasificación automática, antes de guardar nada. */
@Component({
  selector: 'app-classify-dialog',
  imports: [MatDialogModule, MatButtonModule, MatIconModule],
  template: `
    <h2 mat-dialog-title>Revisa los cambios</h2>
    <mat-dialog-content>
      <p class="help">Podrás corregir cualquiera editando el ejercicio.</p>
      @for (change of changes; track change.exerciseId) {
        <div class="change">
          <mat-icon>{{ mode(change).icon }}</mat-icon>
          <div>
            <strong>{{ change.name }}</strong>
            <span>{{ describe(change) }}</span>
          </div>
        </div>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cancelar</button>
      <button mat-flat-button [mat-dialog-close]="true">Aplicar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .help {
      margin-top: 0;
      color: var(--mat-sys-on-surface-variant);
    }

    .change {
      display: flex;
      gap: 12px;
      padding: 8px 0;
      border-top: 0.5px solid var(--tb-separator);

      div {
        display: flex;
        flex-direction: column;
      }

      span {
        font: var(--mat-sys-body-small);
        color: var(--mat-sys-on-surface-variant);
      }
    }
  `
})
export class ClassifyDialogComponent {
  protected readonly changes = inject<ExerciseClassification[]>(MAT_DIALOG_DATA);

  protected mode(change: ExerciseClassification) {
    return LOAD_MODES.find(m => m.value === change.loadMode)!;
  }

  protected describe(change: ExerciseClassification): string {
    const parts = [this.mode(change).label];
    if (change.bodyweightFactor !== null) parts.push(`factor ${change.bodyweightFactor.toLocaleString('es')}`);
    if (change.isUnilateral) parts.push('por lado');
    if (change.secondaryMuscleGroups.length) parts.push(`secundarios: ${change.secondaryMuscleGroups.join(', ')}`);
    return parts.join(' · ');
  }
}
