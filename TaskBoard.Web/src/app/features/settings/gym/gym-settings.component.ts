import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { GymSettingsService } from '../../gym/services/gym-settings.service';
import { DEFAULT_REST } from '../../gym/utils/rest-defaults';
import { Habit } from '../../habits/habit.models';
import { HabitService } from '../../habits/habit.service';

/** Ajustes → Entreno: qué hábito se marca solo al terminar un entreno. */
@Component({
  selector: 'app-gym-settings',
  imports: [FormsModule, RouterLink, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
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

      <h2 class="section">Descanso entre series</h2>
      <div class="group form">
        <mat-form-field appearance="outline">
          <mat-label>Ejercicios básicos (segundos)</mat-label>
          <input matInput type="number" inputmode="numeric" min="15" max="900" name="restBasic"
            [ngModel]="restBasic()" (ngModelChange)="restBasic.set($event)" (change)="saveRest()" [disabled]="loading()" />
          <mat-hint>Sentadilla, peso muerto, press, remo y dominadas</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Resto de ejercicios (segundos)</mat-label>
          <input matInput type="number" inputmode="numeric" min="15" max="900" name="restOther"
            [ngModel]="restOther()" (ngModelChange)="restOther.set($event)" (change)="saveRest()" [disabled]="loading()" />
        </mat-form-field>
      </div>
      <p class="group-footer">
        <mat-icon>timer</mat-icon>
        Se usa cuando el ejercicio no trae descanso de su rutina (los añadidos a mano al entreno, por ejemplo). Por defecto, {{ defaults.basic }} s y {{ defaults.other }} s.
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
    .section {
      margin: 24px 16px 8px;
      font: var(--mat-sys-title-small);
    }
  `
})
export class GymSettingsComponent {
  private readonly settings = inject(GymSettingsService);
  private readonly habitService = inject(HabitService);
  private readonly snackBar = inject(MatSnackBar);
  protected readonly defaults = DEFAULT_REST;

  readonly habits = signal<Habit[]>([]);
  readonly habitId = signal<number | null>(null);
  readonly restBasic = signal<number | null>(DEFAULT_REST.basic);
  readonly restOther = signal<number | null>(DEFAULT_REST.other);
  readonly loading = signal(true);

  constructor() {
    forkJoin({
      habits: this.habitService.getAll(),
      settings: this.settings.get()
    }).subscribe({
      next: ({ habits, settings }) => {
        this.habits.set(habits);
        this.habitId.set(settings.gymHabitId);
        this.restBasic.set(settings.restBasicSeconds);
        this.restOther.set(settings.restOtherSeconds);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }

  save(habitId: number | null): void {
    const previous = this.habitId();
    this.habitId.set(habitId);

    this.send(() => this.habitId.set(previous));
  }

  /** Cada campo se guarda al salir de él; un valor fuera de 15-900 s se corrige y avisa. */
  saveRest(): void {
    const basic = this.clamp(this.restBasic(), DEFAULT_REST.basic);
    const other = this.clamp(this.restOther(), DEFAULT_REST.other);
    const changed = basic !== this.restBasic() || other !== this.restOther();
    this.restBasic.set(basic);
    this.restOther.set(other);
    this.send(() => undefined, changed ? 'Se ha ajustado a entre 15 y 900 segundos' : undefined);
  }

  private clamp(value: number | null, fallback: number): number {
    return Math.min(900, Math.max(15, Math.round(value ?? fallback)));
  }

  private send(onError: () => void, message = 'Guardado'): void {
    this.settings
      .save({ gymHabitId: this.habitId(), restBasicSeconds: this.restBasic() ?? DEFAULT_REST.basic, restOtherSeconds: this.restOther() ?? DEFAULT_REST.other })
      .subscribe({
        next: () => this.snackBar.open(message, 'Vale', { duration: 2500 }),
        error: () => {
          onError();
          this.snackBar.open('No se pudo guardar.', 'Cerrar', { duration: 4000 });
        }
      });
  }
}
