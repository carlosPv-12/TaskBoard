import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { TimeService } from '../../time/time.service';
import { TimerData, WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

@Component({
  selector: 'app-timer-widget',
  imports: [MatButtonModule, MatIconModule, DurationPipe, WidgetPendingComponent],
  template: `
    @if (data(); as data) {
      @if (data.active; as active) {
        <span class="big">{{ since(active.startedAt) | duration }}</span>
        <span class="label">{{ active.title }}</span>
        <button mat-flat-button type="button" (click)="stop()" [disabled]="busy()"><mat-icon>stop</mat-icon>Parar</button>
      } @else if (data.next; as next) {
        <span class="label">A las {{ next.start.slice(0, 5) }}</span>
        <span class="title">{{ next.title }}</span>
        @if (next.areaId !== null || next.taskItemId !== null) {
          <button mat-stroked-button type="button" (click)="start(next.id)" [disabled]="busy()">
            <mat-icon>play_arrow</mat-icon>Empezar
          </button>
        }
      } @else {
        <p class="empty">Nada en marcha ni pendiente hoy.</p>
      }
    } @else {
      <app-widget-pending [failed]="failed()" (retry)="load()" />
    }
  `,
  styleUrl: './widget-list.scss'
})
export class TimerWidgetComponent extends HomeWidget<TimerData> {
  protected readonly type: WidgetType = 'timer';
  private readonly timer = inject(TimeService);

  protected override running(): boolean {
    return !!this.data()?.active;
  }

  protected start(blockId: number): void {
    this.run(this.timer.start({ blockId }));
  }

  protected stop(): void {
    this.run(this.timer.stop());
  }
}
