import { DecimalPipe } from '@angular/common';
import { Component, computed } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PlanData, WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

@Component({
  selector: 'app-plan-widget',
  imports: [DecimalPipe, RouterLink, WidgetPendingComponent],
  template: `
    @if (data(); as plan) {
      <div class="summary">
        <svg class="ring" viewBox="0 0 42 42" role="img" [attr.aria-label]="'Avance del plan: ' + plan.percent + ' %'">
          <circle cx="21" cy="21" r="15.9" class="track" />
          <circle cx="21" cy="21" r="15.9" class="value" [attr.stroke-dasharray]="plan.percent + ' 100'" />
          <text x="21" y="24.5">{{ plan.percent }}%</text>
        </svg>
        <div class="stats column">
          <span><strong>{{ plan.hours | number: '1.0-1' }} h</strong>de {{ plan.hoursGoal | number }}</span>
          <span><strong>{{ plan.milestonesDone }}/{{ plan.milestonesTotal }}</strong>metas cumplidas</span>
        </div>
      </div>
      @if (plan.deload; as week) {
        <p class="deload" role="status">
          <strong>{{ week.active ? 'Semana de descarga' : 'Descarga ' + (week.daysUntil === 1 ? 'mañana' : 'en ' + week.daysUntil + ' días') }}</strong>
          {{ range(week.start, week.end) }}
          @if (size() !== 'S') { · media carga, mitad de series y −10 % de peso }
        </p>
      }
      @if (size() === 'L' && plan.dayNote) { <p class="note">{{ plan.dayNote }}</p> }
      @if (areas().length) {
        <h3>Horas esta semana</h3>
        <ul>
          @for (area of areas(); track area.name) {
            <li [style.--color]="area.color">
              <span class="pair">
                <span>{{ area.name }}</span>
                <strong>{{ area.minutes < 60 ? area.minutes + ' min' : (area.minutes / 60 | number: '1.0-1') + ' h' }}{{ area.goalMinutes ? ' / ' + (area.goalMinutes / 60 | number: '1.0-1') + ' h' : '' }}</strong>
              </span>
              <span class="bar"><span [style.width.%]="width(area)"></span></span>
            </li>
          }
        </ul>
      }
      @if (plan.exams.length) {
        <h3>Próximas metas</h3>
        <ul>
          @for (exam of plan.exams; track exam.taskId) {
            <li><a class="pair" [routerLink]="['/tasks', exam.taskId]"><span>{{ exam.title }}</span><strong>{{ exam.daysLeft }} d</strong></a></li>
          }
        </ul>
      }
    } @else {
      <app-widget-pending [failed]="failed()" (retry)="load()" />
    }
  `,
  styleUrl: './widget-list.scss'
})
export class PlanWidgetComponent extends HomeWidget<PlanData> {
  protected readonly type: WidgetType = 'plan';
  protected readonly areas = computed(() => (this.data()?.areas ?? []).slice(0, this.size() === 'L' ? 8 : 3));

  /** «1–5 mar» (o «28 feb – 4 mar» si cruza de mes). */
  protected range(start: string, end: string): string {
    const day = (iso: string) => new Date(iso + 'T12:00:00');
    const month = (d: Date) => d.toLocaleDateString('es-ES', { month: 'short' }).replace('.', '');
    const [from, to] = [day(start), day(end)];
    return from.getMonth() === to.getMonth()
      ? `${from.getDate()}–${to.getDate()} ${month(to)}`
      : `${from.getDate()} ${month(from)} – ${to.getDate()} ${month(to)}`;
  }

  /** Sin objetivo, la barra se compara con el área que más lleva. */
  protected width(area: PlanData['areas'][number]): number {
    const goal = area.goalMinutes || Math.max(...this.areas().map(a => a.minutes), 1);
    return Math.min(100, (area.minutes / goal) * 100);
  }
}
