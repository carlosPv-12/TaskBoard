import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { environment } from '../../../../environments/environment';
import { Habit } from '../../habits/habit.models';
import { HabitService } from '../../habits/habit.service';

/** Ajustes → Entreno: qué hábito se marca solo al terminar un entreno. */
@Component({
  selector: 'app-gym-settings',
  imports: [FormsModule, RouterLink, MatFormFieldModule, MatIconModule, MatSelectModule],
  template: `
    <section class="settings">
      <a class="back" routerLink="/settings"><mat-icon>chevron_left</mat-icon>Ajustes</a>
      <h1>Entreno</h1>

      <div class="group form">
        <mat-form-field appearance="outline">
          <mat-label>Hábito que se marca al terminar un entreno</mat-label>
          <mat-select panelClass="gym-habit-panel" [ngModel]="habitId()" (ngModelChange)="save($event)" [disabled]="loading()">
            <mat-option [value]="null">Automático (el hábito llamado «Gimnasio»)</mat-option>
            <mat-option [value]="0">Ninguno</mat-option>
            @for (habit of habits(); track habit.id) {
              <mat-option [value]="habit.id">{{ habit.name }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
      </div>
      <p class="group-footer">
        <mat-icon>check_circle</mat-icon>
        Se marca el día del entreno cuando pulsas «Terminar entreno».
      </p>
    </section>
  `,
  styleUrls: ['../settings-shared.scss'],
  styles: `
    .form {
      padding: 16px 16px 4px;
    }
    /* El campo ocupa el ancho de la tarjeta; el panel del select toma el ancho del campo */
    mat-form-field {
      width: 100%;
    }
  `
})
export class GymSettingsComponent {
  private readonly http = inject(HttpClient);
  private readonly habitService = inject(HabitService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly url = `${environment.apiUrl}/gym/settings`;

  readonly habits = signal<Habit[]>([]);
  readonly habitId = signal<number | null>(null);
  readonly loading = signal(true);

  constructor() {
    forkJoin({
      habits: this.habitService.getAll(),
      settings: this.http.get<{ gymHabitId: number | null }>(this.url)
    }).subscribe({
      next: ({ habits, settings }) => {
        this.habits.set(habits);
        this.habitId.set(settings.gymHabitId);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }

  save(habitId: number | null): void {
    const previous = this.habitId();
    this.habitId.set(habitId);

    this.http.put(this.url, { gymHabitId: habitId }).subscribe({
      next: () => this.snackBar.open('Guardado', 'Vale', { duration: 2000 }),
      error: () => {
        this.habitId.set(previous);
        this.snackBar.open('No se pudo guardar.', 'Cerrar', { duration: 4000 });
      }
    });
  }
}
