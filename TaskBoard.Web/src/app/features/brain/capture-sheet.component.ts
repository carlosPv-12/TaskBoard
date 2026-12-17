import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatBottomSheetRef } from '@angular/material/bottom-sheet';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBar } from '@angular/material/snack-bar';
import { CAPTURE_TYPES } from './brain.service';
import { CaptureQueueService } from './capture-queue.service';

/** La hoja de «+ Idea». */
@Component({
  selector: 'app-capture-sheet',
  imports: [FormsModule, MatButtonModule],
  template: `
    <h2>Apuntar en el cerebro</h2>
    <textarea name="text" [(ngModel)]="text" rows="4" maxlength="5000" cdkFocusInitial aria-label="Texto"
      placeholder="Escribe lo que quieras guardar"></textarea>
    <div class="chips" role="radiogroup" aria-label="Tipo">
      @for (option of types; track option.value) {
        <button type="button" role="radio" [attr.aria-checked]="type() === option.value"
          [class.selected]="type() === option.value" (click)="type.set(option.value)">{{ option.label }}</button>
      }
    </div>
    @if (type() === 'enlace') {
      <input type="url" name="link" [(ngModel)]="link" placeholder="https://…" aria-label="Enlace" />
    }
    <button mat-flat-button type="button" class="save" (click)="save()"
      [disabled]="busy() || !(text.trim() || (type() === 'enlace' && link.trim()))">Guardar en el cerebro</button>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: 12px; padding: 8px 0 12px; }
    h2 { margin: 0; font: 700 18px / 1.3 var(--tb-font-display); }
    textarea, input {
      box-sizing: border-box; width: 100%; padding: 12px; border: none; border-radius: 12px;
      background: var(--tb-fill); color: var(--tb-ink); font: 400 16px / 1.4 var(--tb-font); resize: vertical;
    }
    .chips { display: flex; flex-wrap: wrap; gap: 8px; }
    .chips button {
      min-height: 36px; padding: 0 14px; border: none; border-radius: 999px; cursor: pointer;
      background: var(--tb-fill); color: var(--tb-ink); font: 500 14px / 1 var(--tb-font);
    }
    .chips button.selected { background: var(--tb-accent); color: var(--tb-on-accent); }
    .save { min-height: 44px; }
  `
})
export class CaptureSheetComponent {
  private readonly queue = inject(CaptureQueueService);
  private readonly sheet = inject(MatBottomSheetRef);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly types = CAPTURE_TYPES;
  protected readonly type = signal<string>('idea');
  protected readonly busy = signal(false);
  protected text = '';
  protected link = '';

  protected async save(): Promise<void> {
    this.busy.set(true);
    try {
      const link = this.type() === 'enlace' ? this.link.trim() || null : null;
      const result = await this.queue.submit(this.text.trim(), this.type(), link);
      this.sheet.dismiss(true);
      this.snackBar.open(
        result === 'sent' ? 'Guardado en tu cerebro ✓' : 'Se enviará cuando haya conexión', undefined, { duration: 3000 });
    } catch (error) {
      const message = (error as { error?: { error?: string } }).error?.error;
      this.snackBar.open(message ?? 'No se pudo guardar.', 'OK', { duration: 4000 });
      this.busy.set(false);
    }
  }
}
