import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { todayIso } from '../../../shared/utils/local-date';
import { streakUnitLabel } from '../../habits/habit.models';
import { HabitService } from '../../habits/habit.service';
import { HabitToday, WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

@Component({
  selector: 'app-habits-widget',
  imports: [RouterLink, MatButtonModule, MatIconModule, WidgetPendingComponent],
  template: `
    @if (data(); as habits) {
      @if (habits.length === 0) {
        <p class="empty">Todavía no tienes hábitos.</p>
        <a mat-stroked-button routerLink="/habits">Crear el primero</a>
      } @else {
        <ul>
          @for (habit of habits; track habit.id) {
            <li>
              <button type="button" class="check" [class.done]="habit.done" (click)="toggle(habit)" [disabled]="busy()"
                role="checkbox" [attr.aria-checked]="habit.done">
                <mat-icon>{{ habit.done ? 'check_circle' : 'radio_button_unchecked' }}</mat-icon>
                <span class="text">
                  <span class="title">{{ habit.name }}</span>
                  @if (size() !== 'S') {
                    <span class="meta">
                      {{ habit.weekCount }}/{{ habit.target }} esta semana
                      @if (habit.streak) { · racha de {{ habit.streak }} {{ unit(habit) }} }
                    </span>
                  }
                </span>
              </button>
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
export class HabitsWidgetComponent extends HomeWidget<HabitToday[]> {
  protected readonly type: WidgetType = 'habits';
  private readonly habits = inject(HabitService);

  protected unit(habit: HabitToday): string {
    return streakUnitLabel(habit.streak, habit.streakUnit);
  }

  protected toggle(habit: HabitToday): void {
    this.run(this.habits.toggleLog(habit.id, { date: todayIso(), completed: !habit.done }));
  }
}
