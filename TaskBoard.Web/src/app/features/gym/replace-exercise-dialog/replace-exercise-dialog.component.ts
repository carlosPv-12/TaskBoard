import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { normalizeText } from '../../../shared/utils/normalize-text';
import { Exercise } from '../models/exercise.models';

export interface ReplaceExerciseData {
  /** El ejercicio que se quiere cambiar. */
  name: string;
  muscleGroup: string | null;
  /** Los que se pueden poner en su lugar (el catálogo sin los que ya están en el entreno). */
  options: Exercise[];
}

/** «Cambiar por otro»: busca en el catálogo; salen primero los del mismo grupo muscular. */
@Component({
  selector: 'app-replace-exercise-dialog',
  imports: [MatDialogModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>Cambiar «{{ data.name }}» por…</h2>
    <mat-dialog-content>
      <mat-form-field appearance="outline" subscriptSizing="dynamic" class="search">
        <mat-label>Buscar ejercicio</mat-label>
        <mat-icon matPrefix>search</mat-icon>
        <input matInput #box (input)="query.set(box.value)" autocomplete="off" />
      </mat-form-field>
      <ul class="options">
        @for (exercise of shown(); track exercise.id) {
          <li>
            <button type="button" (click)="ref.close(exercise)">
              <span class="name">{{ exercise.name }}</span>
              <span class="meta">{{ exercise.muscleGroup }}{{ exercise.muscleGroup === data.muscleGroup ? ' · mismo grupo' : '' }}</span>
            </button>
          </li>
        } @empty {
          <li class="empty">{{ data.options.length === 0 ? 'No hay más ejercicios en el catálogo.' : 'Ningún ejercicio coincide.' }}</li>
        }
      </ul>
      <p class="hint">Conserva el sitio, el descanso y las notas. Si ya tiene series, quítalas antes.</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cancelar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .search { width: 100%; }
    .options { list-style: none; margin: 12px 0 0; padding: 0; max-height: 46vh; overflow-y: auto; }
    .options button {
      display: flex; flex-direction: column; align-items: flex-start; width: 100%; min-height: 48px;
      padding: 8px 4px; border: 0; border-bottom: 1px solid var(--mat-sys-outline-variant);
      background: none; color: inherit; font: inherit; text-align: left; cursor: pointer;
    }
    .name { font: var(--mat-sys-body-large); overflow-wrap: anywhere; }
    .meta { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .empty, .hint { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
  `
})
export class ReplaceExerciseDialogComponent {
  protected readonly data = inject<ReplaceExerciseData>(MAT_DIALOG_DATA);
  protected readonly ref = inject<MatDialogRef<ReplaceExerciseDialogComponent, Exercise>>(MatDialogRef);
  protected readonly query = signal('');

  protected readonly shown = computed(() => {
    const q = normalizeText(this.query());
    const same = (e: Exercise) => (e.muscleGroup === this.data.muscleGroup ? 0 : 1);
    return this.data.options
      .filter(e => !q || normalizeText(e.name).includes(q) || normalizeText(e.muscleGroup).includes(q))
      .sort((a, b) => same(a) - same(b) || a.name.localeCompare(b.name, 'es'));
  });
}
