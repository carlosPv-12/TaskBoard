import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

export interface BrainWidgetData {
  connected: boolean;
  questions: string[];
  pendingCaptures: number;
}

@Component({
  selector: 'app-brain-widget',
  imports: [RouterLink, WidgetPendingComponent],
  template: `
    @if (data(); as brain) {
      @if (!brain.connected) {
        <p class="empty">Cerebro sin conectar.</p>
      } @else {
        @if (brain.questions.length) {
          <ul>
            @for (question of brain.questions.slice(0, 3); track $index) {
              <li><a routerLink="/brain">{{ question }}</a></li>
            }
          </ul>
        } @else {
          <p class="empty">Claude no tiene preguntas pendientes.</p>
        }
        <a class="more" routerLink="/brain/captures">
          {{ brain.pendingCaptures }} {{ brain.pendingCaptures === 1 ? 'captura' : 'capturas' }} sin procesar
        </a>
      }
    } @else {
      <app-widget-pending [failed]="failed()" (retry)="load()" />
    }
  `,
  styleUrl: './widget-list.scss'
})
export class BrainWidgetComponent extends HomeWidget<BrainWidgetData> {
  protected readonly type: WidgetType = 'brain';
}
