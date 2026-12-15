import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { FinishSessionRequest } from '../models/workout-session.models';

const RPE_HELP: Record<number, string> = {
  1: 'Muy fácil',
  3: 'Fácil',
  5: 'Normal',
  7: 'Duro',
  9: 'Muy duro',
  10: 'Al límite'
};

/** "¿Cómo de duro fue?" (1-10) y notas opcionales. */
@Component({
  selector: 'app-finish-dialog',
  imports: [FormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>Terminar entreno</h2>
    <mat-dialog-content>
      <p class="question">¿Cómo de duro fue?</p>
      <div class="scale" role="radiogroup" aria-label="Dureza del entreno de 1 a 10">
        @for (n of numbers; track n) {
          <button
            type="button"
            role="radio"
            [attr.aria-checked]="rpe() === n"
            [class.on]="rpe() === n"
            (click)="rpe.set(rpe() === n ? null : n)">
            {{ n }}
          </button>
        }
      </div>
      <p class="help">{{ help() }}</p>

      <mat-form-field appearance="outline" subscriptSizing="dynamic" class="notes">
        <mat-label>Notas (opcional)</mat-label>
        <textarea matInput rows="3" maxlength="1000" [ngModel]="notes()" (ngModelChange)="notes.set($event)"></textarea>
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Seguir entrenando</button>
      <button mat-flat-button (click)="finish()">Terminar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .question {
      margin: 0 0 8px;
      font: 600 16px var(--tb-font);
    }

    .scale {
      display: grid;
      grid-template-columns: repeat(10, 1fr);
      gap: 4px;

      button {
        height: 40px;
        border: 0;
        border-radius: 10px;
        background: var(--tb-fill);
        color: var(--tb-ink);
        font: 600 15px var(--tb-font);
        cursor: pointer;

        &.on {
          background: var(--tb-accent);
          color: var(--tb-on-accent);
        }
      }
    }

    .help {
      min-height: 20px;
      margin: 6px 0 12px;
      font: var(--mat-sys-body-small);
      color: var(--mat-sys-on-surface-variant);
    }

    .notes {
      width: min(380px, 78vw);
    }
  `
})
export class FinishDialogComponent {
  private readonly dialogRef = inject<MatDialogRef<FinishDialogComponent, FinishSessionRequest>>(MatDialogRef);
  protected readonly data = inject<{ finishedAt?: string } | null>(MAT_DIALOG_DATA, { optional: true });

  protected readonly numbers = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
  readonly rpe = signal<number | null>(null);
  readonly notes = signal('');

  protected help(): string {
    const n = this.rpe();
    if (n === null) return '1 = muy fácil · 10 = al límite. Puedes dejarlo sin marcar.';
    return RPE_HELP[n] ?? `${n} de 10`;
  }

  finish(): void {
    this.dialogRef.close({
      sessionRpe: this.rpe(),
      notes: this.notes().trim() || null,
      finishedAt: this.data?.finishedAt
    });
  }
}
