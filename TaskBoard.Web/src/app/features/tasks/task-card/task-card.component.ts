import { Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { todayIso } from '../../../shared/utils/local-date';
import { ProgressBarComponent } from '../progress-bar/progress-bar.component';
import { Area, TASK_KINDS, Task } from '../task.models';
import { dueLabel, sessionSecondsOf, totalSecondsOf } from '../task-time';

/** Tarjeta de una tarea larga (curso, proyecto o meta). */
@Component({
  selector: 'app-task-card',
  imports: [RouterLink, MatButtonModule, MatIconModule, DurationPipe, ProgressBarComponent],
  template: `
    <article [style.--bar-color]="area()?.color">
      <a class="main" [routerLink]="['/tasks', task().id]">
        <span class="kind"><mat-icon>{{ kind().icon }}</mat-icon></span>
        <span class="text">
          <span class="title">{{ task().title }}</span>
          <span class="meta">
            {{ area()?.name ?? kind().label }}
            @if (due(); as due) { · {{ due }} }
          </span>
        </span>
      </a>
      @if (task().activeEntryId !== null) {
        <button mat-flat-button class="stop" type="button" [disabled]="busy()" (click)="stopTimer.emit()"
          aria-label="Parar el cronómetro">
          <mat-icon>stop</mat-icon> {{ session() | duration }}
        </button>
      } @else {
        <button mat-icon-button type="button" [disabled]="busy()" (click)="startTimer.emit()"
          [attr.aria-label]="'Empezar ' + task().title">
          <mat-icon>play_arrow</mat-icon>
        </button>
      }
      <app-progress-bar [percent]="task().percent" [label]="'Progreso de ' + task().title" />
      <span class="hours">
        {{ total() | duration: 'short' }}
        @if (task().targetMinutes; as target) { de {{ target * 60 | duration: 'short' }} }
        @if (task().subtasks.length) { · {{ doneSubtasks() }}/{{ task().subtasks.length }} pasos }
      </span>
    </article>
  `,
  styles: `
    article {
      display: grid;
      grid-template-columns: minmax(0, 1fr) auto;
      gap: 8px;
      align-items: center;
      padding: 14px 14px 12px 16px;
      border-radius: 14px;
      background: var(--tb-panel);
    }
    .main { display: flex; align-items: center; gap: 12px; min-width: 0; color: inherit; text-decoration: none; }
    .kind {
      display: grid;
      place-items: center;
      flex-shrink: 0;
      width: 36px;
      height: 36px;
      border-radius: 10px;
      background: color-mix(in srgb, var(--bar-color, var(--tb-accent)) 16%, transparent);
      color: var(--bar-color, var(--tb-accent));
    }
    .text { display: flex; flex-direction: column; min-width: 0; }
    .title { font: 600 16px / 1.3 var(--tb-font); overflow-wrap: anywhere; }
    .meta, .hours { font: 400 13px / 1.35 var(--tb-font); color: var(--tb-ink-2); font-variant-numeric: tabular-nums; }
    app-progress-bar, .hours { grid-column: 1 / -1; }
    .stop {
      --mat-button-filled-container-color: var(--mat-sys-error);
      --mat-button-filled-label-text-color: var(--mat-sys-on-error);
      font-variant-numeric: tabular-nums;
    }
  `
})
export class TaskCardComponent {
  readonly task = input.required<Task>();
  readonly area = input<Area | undefined>(undefined);
  readonly now = input.required<number>();
  readonly busy = input(false);

  readonly startTimer = output<void>();
  readonly stopTimer = output<void>();

  protected readonly kind = computed(() => TASK_KINDS.find(k => k.value === this.task().kind)!);
  protected readonly session = computed(() => sessionSecondsOf(this.task(), this.now()));
  protected readonly total = computed(() => totalSecondsOf(this.task(), this.now()));
  protected readonly doneSubtasks = computed(() => this.task().subtasks.filter(s => s.isDone).length);
  protected readonly due = computed(() => {
    const date = this.task().dueDate;
    return date ? dueLabel(date, todayIso()) : null;
  });
}
