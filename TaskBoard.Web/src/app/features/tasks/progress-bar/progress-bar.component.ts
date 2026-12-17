import { Component, input } from '@angular/core';

/** Barra fina y animada con el % a la derecha. El color sale de --bar-color. */
@Component({
  selector: 'app-progress-bar',
  template: `
    <div class="track" role="progressbar" aria-valuemin="0" aria-valuemax="100" [attr.aria-valuenow]="percent()"
      [attr.aria-label]="label()">
      <div class="fill" [style.width.%]="percent()"></div>
    </div>
    <span class="value">{{ percent() }} %</span>
  `,
  styles: `
    :host { display: flex; align-items: center; gap: 10px; }
    .track { flex: 1; height: 6px; border-radius: 3px; overflow: hidden; background: var(--tb-fill); }
    .fill {
      height: 100%;
      border-radius: 3px;
      background: var(--bar-color, var(--tb-accent));
      transition: width 0.6s ease;
      animation: grow 0.6s ease;
    }
    @keyframes grow { from { width: 0; } }
    .value { min-width: 44px; text-align: right; font: 600 13px / 1 var(--tb-font); font-variant-numeric: tabular-nums; }
    @media (prefers-reduced-motion: reduce) { .fill { transition: none; animation: none; } }
  `
})
export class ProgressBarComponent {
  readonly percent = input.required<number>();
  readonly label = input('Progreso');
}
