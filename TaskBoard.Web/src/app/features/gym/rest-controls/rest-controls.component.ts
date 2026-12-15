import { Component, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RestTimerService } from '../services/rest-timer.service';

/**
 * Descanso manual: arrancar uno sin marcar una serie (60, 90, 120 o 180 s) y, mientras corre, ±15 s.
 * Se usa en la barra «Entreno en curso» y en el entreno. El descanso automático tras cada serie sigue igual.
 */
@Component({
  selector: 'app-rest-controls',
  imports: [MatIconModule],
  template: `
    @if (rest.running()) {
      <span class="time" role="timer" aria-live="off">{{ rest.text() }}</span>
      @if (showLabel()) {
        <span class="label">{{ rest.label() }}</span>
      }
      <button type="button" class="step" (click)="rest.adjust(-15)" aria-label="Restar 15 segundos">−15</button>
      <button type="button" class="step" (click)="rest.adjust(15)" aria-label="Sumar 15 segundos">+15</button>
      <button type="button" class="stop" (click)="rest.stop()" aria-label="Parar el descanso">
        <mat-icon>close</mat-icon>
      </button>
    } @else {
      <button type="button" class="start" (click)="picking.set(!picking())" [attr.aria-expanded]="picking()" aria-label="Empezar un descanso">
        <mat-icon>timer</mat-icon>
        @if (showLabel()) {
          <span>Descanso</span>
        }
      </button>
      @if (picking()) {
        <div class="presets" role="group" aria-label="Duración del descanso">
          @for (seconds of rest.presets; track seconds) {
            <button type="button" (click)="begin(seconds)">{{ text(seconds) }}</button>
          }
        </div>
      }
    }
  `,
  styles: `
    :host {
      position: relative;
      display: inline-flex;
      align-items: center;
      gap: 6px;
      color: inherit;
    }

    button {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 4px;
      min-width: 44px;
      height: 36px;
      padding: 0 10px;
      border: 0;
      border-radius: 999px;
      background: color-mix(in srgb, currentColor 16%, transparent);
      color: inherit;
      font: 600 14px var(--tb-font);
      cursor: pointer;
    }

    // Duraciones rápidas: una fila flotante encima del botón (no empuja ni ensancha la barra)
    .presets {
      position: absolute;
      right: 0;
      bottom: calc(100% + 8px);
      z-index: 120;
      display: flex;
      gap: 6px;
      padding: 8px;
      border-radius: 16px;
      background: var(--tb-panel, #fff);
      color: var(--tb-ink, #000);
      box-shadow: var(--tb-shadow-pop);

      button {
        background: var(--tb-fill);
      }
    }

    .stop {
      min-width: 36px;
      padding: 0;
    }

    .time {
      font: 700 18px var(--tb-font-display);
      font-variant-numeric: tabular-nums;
    }

    .label {
      max-width: 110px;
      overflow: hidden;
      font: 400 13px var(--tb-font);
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .mat-icon {
      width: 20px;
      height: 20px;
      font-size: 20px;
    }
  `
})
export class RestControlsComponent {
  protected readonly rest = inject(RestTimerService);

  /** Muestra textos junto a los iconos (en la barra del entreno hay sitio; en la barra inferior no). */
  readonly showLabel = input(false);
  protected readonly picking = signal(false);

  protected begin(seconds: number): void {
    this.picking.set(false);
    this.rest.startManual(seconds);
  }

  protected text(seconds: number): string {
    return seconds % 60 === 0 ? `${seconds / 60} min` : `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
  }
}
