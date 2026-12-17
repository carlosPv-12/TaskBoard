import { DecimalPipe } from '@angular/common';
import { Component, computed } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { BodyData, WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

@Component({
  selector: 'app-body-widget',
  imports: [DecimalPipe, RouterLink, MatButtonModule, WidgetPendingComponent],
  template: `
    @if (data(); as body) {
      @if (body.weightKg === null) {
        <p class="empty">Sin medidas todavía.</p>
        <a mat-stroked-button routerLink="/settings/body">Apuntar peso</a>
      } @else {
        <a class="text" routerLink="/settings/body">
          <span class="big">{{ body.weightKg | number: '1.0-1' }}<small> kg</small></span>
          <span class="meta">
            @if (body.change30 !== null) {
              {{ body.change30 > 0 ? '+' : '' }}{{ body.change30 | number: '1.0-1' }} kg en 30 días
            } @else { Sin referencia de hace 30 días }
          </span>
          @if (line(); as points) {
            <svg class="spark" viewBox="0 0 100 30" preserveAspectRatio="none" aria-hidden="true">
              <polyline [attr.points]="points" />
            </svg>
          }
        </a>
      }
    } @else {
      <app-widget-pending [failed]="failed()" (retry)="load()" />
    }
  `,
  styleUrl: './widget-list.scss'
})
export class BodyWidgetComponent extends HomeWidget<BodyData> {
  protected readonly type: WidgetType = 'body';

  protected readonly line = computed(() => {
    const points = this.data()?.points ?? [];
    if (points.length < 2) return null;
    const weights = points.map(p => p.weightKg);
    const min = Math.min(...weights);
    const range = Math.max(...weights) - min || 1;
    return points
      .map((p, i) => `${(i / (points.length - 1)) * 100},${28 - ((p.weightKg - min) / range) * 26}`)
      .join(' ');
  });
}
