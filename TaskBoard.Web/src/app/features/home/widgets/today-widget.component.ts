import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { madridTime, todayIso } from '../../../shared/utils/local-date';
import { DayBlock } from '../../day/day.models';
import { TimeService } from '../../time/time.service';
import { TodayData, WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

@Component({
  selector: 'app-today-widget',
  imports: [RouterLink, MatButtonModule, MatIconModule, DurationPipe, WidgetPendingComponent],
  template: `
    @if (data(); as data) {
      @if (size() === 'L' && data.day.note) { <p class="note">{{ data.day.note }}</p> }
      @if (data.day.blocks.length === 0) {
        <p class="empty">Claude aún no ha preparado tu día. Di 'empezar el día' en la app de Claude.</p>
        <a mat-stroked-button [routerLink]="['/day', today]">Crear a mano</a>
      } @else {
        <ul>
          @for (block of visible(); track block.id) {
            <li [class.current]="isCurrent(block)" [class.done]="block.status === 'Done'"
              [class.skipped]="block.status === 'Skipped'" [style.--color]="color(block)">
              <span class="hour">{{ block.start.slice(0, 5) }}</span>
              <a class="text" [routerLink]="['/day', today]">
                <span class="title">{{ block.title }}</span>
                @if (isCurrent(block) || block.activeStartedAt) {
                  <span class="bar"><span [style.width.%]="percent(block)"></span></span>
                  <span class="meta">{{ seconds(block) | duration: 'short' }} de {{ block.plannedMinutes * 60 | duration: 'short' }}</span>
                }
              </a>
              @if (canTime(block)) {
                <button mat-icon-button type="button" (click)="toggle(block)" [disabled]="busy()"
                  [attr.aria-label]="(block.activeStartedAt ? 'Parar ' : 'Empezar cronómetro de ') + block.title">
                  <mat-icon>{{ block.activeStartedAt ? 'stop_circle' : 'play_circle' }}</mat-icon>
                </button>
              }
            </li>
          }
        </ul>
        @if (data.day.blocks.length > visible().length) {
          <a class="more" [routerLink]="['/day', today]">Ver los {{ data.day.blocks.length }} bloques</a>
        }
      }
    } @else {
      <app-widget-pending [failed]="failed()" (retry)="load()" />
    }
  `,
  styleUrl: './widget-list.scss'
})
export class TodayWidgetComponent extends HomeWidget<TodayData> {
  protected readonly type: WidgetType = 'today';
  private readonly timer = inject(TimeService);
  protected readonly today = todayIso();

  /** En M, el actual y los siguientes; en L, todo lo que quepa. */
  protected readonly visible = computed(() => {
    const blocks = this.data()?.day.blocks ?? [];
    if (this.size() === 'L') return blocks.slice(0, 10);
    const now = madridTime(new Date(this.now()));
    const first = blocks.findIndex(b => b.end.slice(0, 5) > now);
    return blocks.slice(first < 0 ? Math.max(0, blocks.length - 3) : first).slice(0, 3);
  });

  protected override running(): boolean {
    return this.data()?.day.blocks.some(b => b.activeStartedAt) ?? false;
  }

  protected isCurrent(block: DayBlock): boolean {
    const now = madridTime(new Date(this.now()));
    return block.start.slice(0, 5) <= now && now < block.end.slice(0, 5);
  }

  protected color(block: DayBlock): string | undefined {
    return this.data()?.areas.find(a => a.id === block.areaId)?.color;
  }

  protected seconds(block: DayBlock): number {
    return block.trackedSeconds + this.since(block.activeStartedAt);
  }

  protected percent(block: DayBlock): number {
    return Math.min(100, (this.seconds(block) / (block.plannedMinutes * 60)) * 100);
  }

  protected canTime(block: DayBlock): boolean {
    if (block.activeStartedAt) return true;
    return (block.areaId !== null || block.taskItemId !== null)
      && (block.status === 'Pending' || block.status === 'InProgress');
  }

  protected toggle(block: DayBlock): void {
    this.run(block.activeStartedAt ? this.timer.stop() : this.timer.start({ blockId: block.id }));
  }
}
