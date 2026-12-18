import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatBottomSheetRef } from '@angular/material/bottom-sheet';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { DictationService } from '../../core/native/dictation.service';
import { CAPTURE_TYPES } from './brain.service';
import { CaptureQueueService } from './capture-queue.service';

/** La hoja de «+ Idea». */
@Component({
  selector: 'app-capture-sheet',
  imports: [FormsModule, MatButtonModule, MatIconModule],
  template: `
    <h2>Apuntar en el cerebro</h2>
    <div class="field">
      <textarea name="text" [(ngModel)]="text" rows="4" maxlength="5000" cdkFocusInitial aria-label="Texto"
        placeholder="Escribe o dicta lo que quieras guardar"></textarea>
      @if (dictation.available) {
        <button type="button" class="mic" [class.listening]="listening()" (click)="dictate()"
          [attr.aria-label]="listening() ? 'Parar el dictado' : 'Dictar'" [attr.aria-pressed]="listening()">
          <mat-icon>{{ listening() ? 'stop' : 'mic' }}</mat-icon>
        </button>
      }
    </div>
    @if (listening()) { <p class="hint" role="status">Escuchando…</p> }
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
    .field { position: relative; }
    .field textarea { padding-right: 56px; }
    .mic {
      position: absolute; top: 6px; right: 6px; width: 44px; height: 44px; border: none; border-radius: 50%;
      display: grid; place-items: center; cursor: pointer; background: var(--tb-panel); color: var(--tb-accent);
    }
    .mic.listening { background: var(--tb-accent); color: var(--tb-on-accent); }
    .hint { margin: -4px 0 0; font: 500 13px / 1.3 var(--tb-font); color: var(--tb-ink-2); }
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

  protected readonly dictation = inject(DictationService);
  protected readonly types = CAPTURE_TYPES;
  protected readonly listening = signal(false);
  protected readonly type = signal<string>('idea');
  protected readonly busy = signal(false);
  protected text = '';
  protected link = '';

  /** Añade lo dictado al final del texto (o para el dictado si ya está escuchando). */
  protected async dictate(): Promise<void> {
    if (this.listening()) {
      this.dictation.stop();
      return;
    }
    this.listening.set(true);
    try {
      const heard = await this.dictation.dictate();
      if (heard) this.text = (this.text.trim() ? this.text.trimEnd() + ' ' : '') + heard;
    } catch (error) {
      this.snackBar.open((error as Error).message, 'OK', { duration: 4000 });
    } finally {
      this.listening.set(false);
    }
  }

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
