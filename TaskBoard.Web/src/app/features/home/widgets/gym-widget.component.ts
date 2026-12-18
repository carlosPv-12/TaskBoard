import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { todayIso } from '../../../shared/utils/local-date';
import { ActiveSessionService } from '../../gym/services/active-session.service';
import { WorkoutSessionService } from '../../gym/services/workout-session.service';
import { GymData, WidgetType } from '../home.models';
import { HomeWidget, WidgetPendingComponent } from './home-widget';

@Component({
  selector: 'app-gym-widget',
  imports: [DecimalPipe, RouterLink, MatButtonModule, MatIconModule, WidgetPendingComponent],
  template: `
    @if (data(); as data) {
      <span class="title">{{ data.routine ? 'Hoy toca ' + data.routine.name : 'Hoy no hay rutina' }}</span>
      @if (data.activeSessionId; as id) {
        <a mat-flat-button [routerLink]="['/gym/sessions', id]">Seguir entreno</a>
      } @else if (data.routine; as routine) {
        <button mat-flat-button type="button" (click)="start(routine.id)" [disabled]="busy()">
          <mat-icon>play_arrow</mat-icon>Empezar
        </button>
      } @else {
        <a mat-stroked-button routerLink="/gym">Ir al gimnasio</a>
      }
      @if (size() !== 'S') {
        <div class="stats">
          <span><strong>{{ data.weekSessions }}/{{ data.weeklyTarget }}</strong>esta semana</span>
          <span><strong>{{ data.streakWeeks }}</strong>{{ streakLabel(data) }}</span>
        </div>
      }
      @if (size() === 'L') {
        @if (data.records.length) {
          <h3>Últimos récords</h3>
          <ul>
            @for (record of data.records; track $index) {
              <li class="pair"><span>{{ record.exerciseName }}</span><strong>{{ record.oneRepMaxKg | number: '1.0-1' }} kg</strong></li>
            }
          </ul>
        }
        @if (data.improved.length) {
          <h3>Mejoran este mes</h3>
          <ul>
            @for (item of data.improved; track item.exerciseId) {
              <li class="pair"><span>{{ item.name }}</span><strong class="up">↑ {{ item.percent | number: '1.0-1' }} %</strong></li>
            }
          </ul>
        }
      }
    } @else {
      <app-widget-pending [failed]="failed()" (retry)="load()" />
    }
  `,
  styleUrl: './widget-list.scss'
})
export class GymWidgetComponent extends HomeWidget<GymData> {
  protected readonly type: WidgetType = 'gym';
  private readonly sessions = inject(WorkoutSessionService);
  private readonly activeSession = inject(ActiveSessionService);
  private readonly router = inject(Router);

  protected streakLabel(data: GymData): string {
    const one = data.streakWeeks === 1;
    return data.streakUnit === 'days' ? (one ? 'día seguido' : 'días seguidos') : one ? 'semana seguida' : 'semanas seguidas';
  }

  protected start(routineId: number): void {
    this.busy.set(true);
    this.sessions
      .start({ date: todayIso(), routineIds: [routineId] })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: session => {
          this.activeSession.set(session);
          void this.router.navigate(['/gym/sessions', session.id]);
        },
        error: (error: HttpErrorResponse) => {
          if (error.status === 409 && error.error?.activeSessionId) {
            void this.router.navigate(['/gym/sessions', error.error.activeSessionId]);
            return;
          }
          this.snackBar.open('No se pudo empezar el entreno.', 'OK', { duration: 4000 });
        }
      });
  }
}
