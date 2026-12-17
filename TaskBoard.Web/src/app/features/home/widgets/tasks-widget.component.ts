import { Component, computed } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { parseIsoDate, todayIso } from '../../../shared/utils/local-date';
import { LongTasks, WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

@Component({
  selector: 'app-tasks-widget',
  imports: [RouterLink, MatButtonModule, DurationPipe, WidgetPendingComponent],
  template: `
    @if (data(); as tasks) {
      @if (tasks.length === 0) {
        <p class="empty">No hay cursos ni proyectos en marcha.</p>
        <a mat-stroked-button routerLink="/tasks">Crear uno</a>
      } @else {
        <ul>
          @for (task of visible(); track task.id) {
            <li>
              <a class="text" [routerLink]="['/tasks', task.id]">
                <span class="pair"><span class="title">{{ task.title }}</span><strong>{{ task.percent }} %</strong></span>
                <span class="bar"><span [style.width.%]="task.percent"></span></span>
                <span class="meta">
                  {{ task.trackedSeconds | duration: 'short' }}
                  @if (task.targetMinutes) { de {{ task.targetMinutes * 60 | duration: 'short' }} }
                  @if (task.dueDate) { · {{ countdown(task.dueDate) }} }
                </span>
              </a>
            </li>
          }
        </ul>
      }
    } @else {
      <app-widget-pending [failed]="failed()" (retry)="load()" />
    }
  `,
  styleUrl: './widget-list.scss'
})
export class TasksWidgetComponent extends HomeWidget<LongTasks> {
  protected readonly type: WidgetType = 'tasks';
  protected readonly visible = computed(() => (this.data() ?? []).slice(0, this.size() === 'L' ? 8 : 3));

  protected countdown(dueDate: string): string {
    const days = Math.round((parseIsoDate(dueDate).getTime() - parseIsoDate(todayIso()).getTime()) / 86_400_000);
    if (days < 0) return 'vencida';
    if (days === 0) return 'vence hoy';
    return days === 1 ? 'falta 1 día' : `faltan ${days} días`;
  }
}
