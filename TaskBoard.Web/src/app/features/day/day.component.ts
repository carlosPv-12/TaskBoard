import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Observable, filter, finalize, forkJoin, switchMap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../shared/components/confirm-dialog/confirm-dialog.component';
import { DurationPipe } from '../../shared/pipes/duration.pipe';
import { addDays, madridTime, parseIsoDate, todayIso } from '../../shared/utils/local-date';
import { Routine } from '../gym/models/routine.models';
import { ActiveSessionService } from '../gym/services/active-session.service';
import { RoutineService } from '../gym/services/routine.service';
import { WorkoutSessionService } from '../gym/services/workout-session.service';
import { Habit } from '../habits/habit.models';
import { HabitService } from '../habits/habit.service';
import { Area, Task } from '../tasks/task.models';
import { TaskService } from '../tasks/task.service';
import { TimeService } from '../time/time.service';
import { BlockDialogComponent, BlockDialogData } from './block-dialog.component';
import { BLOCK_KINDS, BlockStatus, Day, DayBlock, SaveBlockRequest } from './day.models';
import { DayService } from './day.service';

/** El horario de un día: nota arriba, línea de tiempo y resumen por área. */
@Component({
  selector: 'app-day',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatProgressBarModule,
    DurationPipe
  ],
  templateUrl: './day.component.html',
  styleUrl: './day.component.scss'
})
export class DayComponent {
  /** Parámetro de la ruta, "yyyy-MM-dd". */
  readonly date = input.required<string>();

  private readonly days = inject(DayService);
  private readonly timer = inject(TimeService);
  private readonly taskService = inject(TaskService);
  private readonly routineService = inject(RoutineService);
  private readonly habitService = inject(HabitService);
  private readonly sessions = inject(WorkoutSessionService);
  private readonly activeSession = inject(ActiveSessionService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);

  readonly day = signal<Day | null>(null);
  readonly areas = signal<Area[]>([]);
  readonly tasks = signal<Task[]>([]);
  readonly routines = signal<Routine[]>([]);
  readonly habits = signal<Habit[]>([]);
  readonly failed = signal(false);
  readonly busy = signal(false);
  readonly time = signal(madridTime());
  readonly today = signal(todayIso());
  readonly now = signal(Date.now());

  protected readonly isToday = computed(() => this.date() === this.today());
  protected readonly title = computed(() => parseIsoDate(this.date()));
  protected readonly previous = computed(() => addDays(this.date(), -1));
  protected readonly next = computed(() => addDays(this.date(), 1));

  private readonly areaById = computed(() => new Map(this.areas().map(a => [a.id, a])));

  /** Minutos previstos y hechos por área (los descansos no cuentan). */
  protected readonly summary = computed(() => {
    const totals = new Map<number | null, { planned: number; done: number }>();
    for (const block of this.day()?.blocks ?? []) {
      if (block.kind === 'Break') continue;
      const total = totals.get(block.areaId) ?? { planned: 0, done: 0 };
      total.planned += block.plannedMinutes;
      total.done += this.seconds(block) / 60;
      totals.set(block.areaId, total);
    }
    return [...totals].map(([areaId, total]) => ({
      area: areaId === null ? undefined : this.areaById().get(areaId),
      ...total
    }));
  });

  constructor() {
    effect(() => {
      this.date();
      untracked(() => {
        this.day.set(null);
        this.load();
      });
    });

    const clock = setInterval(() => {
      this.time.set(madridTime());
      this.today.set(todayIso());
    }, 30_000);
    inject(DestroyRef).onDestroy(() => clearInterval(clock));

    // Cada segundo solo mientras algún bloque tenga el cronómetro en marcha
    effect(onCleanup => {
      if (!this.day()?.blocks.some(b => b.activeStartedAt)) return;
      this.now.set(Date.now());
      const tick = setInterval(() => this.now.set(Date.now()), 1000);
      onCleanup(() => clearInterval(tick));
    });
  }

  load(): void {
    const date = this.date();
    this.failed.set(false);
    forkJoin({
      day: this.days.get(date),
      areas: this.taskService.getAreas(),
      tasks: this.taskService.getAll(),
      routines: this.routineService.getAll(),
      habits: this.habitService.getAll()
    }).subscribe({
      next: result => {
        if (date !== this.date()) return; // se ha cambiado de día mientras tanto
        this.day.set(result.day);
        this.areas.set(result.areas);
        this.tasks.set(result.tasks.filter(t => !t.isDone));
        this.routines.set(result.routines.filter(r => !r.isArchived));
        this.habits.set(result.habits);
      },
      error: () => this.failed.set(true)
    });
  }

  protected color(block: DayBlock): string | undefined {
    if (block.areaId !== null) return this.areaById().get(block.areaId)?.color;
    if (block.kind === 'Gym') return 'var(--tb-gym)';
    if (block.kind === 'Habit') return 'var(--tb-habits)';
    return undefined;
  }

  protected icon(block: DayBlock): string {
    return BLOCK_KINDS.find(k => k.value === block.kind)!.icon;
  }

  protected isCurrent(block: DayBlock): boolean {
    return this.isToday() && block.start.slice(0, 5) <= this.time() && this.time() < block.end.slice(0, 5);
  }

  /** Segundos reales del bloque, contando lo que está en marcha. */
  protected seconds(block: DayBlock): number {
    const running = block.activeStartedAt ? Math.max(0, (this.now() - Date.parse(block.activeStartedAt)) / 1000) : 0;
    return Math.floor(block.trackedSeconds + running);
  }

  protected percent(block: DayBlock): number {
    return Math.min(100, (this.seconds(block) / (block.plannedMinutes * 60)) * 100);
  }

  protected toggleTimer(block: DayBlock): void {
    this.run(block.activeStartedAt ? this.timer.stop() : this.timer.start({ blockId: block.id }));
  }

  /** Solo se puede apuntar en algo con área o tarea, y hoy. */
  protected canTime(block: DayBlock): boolean {
    if (block.activeStartedAt) return true;
    return this.isToday() && (block.areaId !== null || block.taskItemId !== null)
      && (block.status === 'Pending' || block.status === 'InProgress');
  }

  protected areaName(block: DayBlock): string | undefined {
    return block.areaId === null ? undefined : this.areaById().get(block.areaId)?.name;
  }

  protected setStatus(block: DayBlock, status: BlockStatus): void {
    this.run(this.days.setStatus(block.id, status), () => {
      if (status === 'Done' && block.habitId !== null && this.isToday()) this.askHabit(block.habitId);
    });
  }

  protected startWorkout(block: DayBlock): void {
    this.busy.set(true);
    this.sessions
      .start({ date: this.date(), routineIds: block.routineId === null ? [] : [block.routineId] })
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
          this.notify(error.error?.error ?? 'No se pudo empezar el entreno.');
        }
      });
  }

  protected edit(block?: DayBlock): void {
    const blocks = this.day()?.blocks ?? [];
    const last = blocks.at(-1)?.end.slice(0, 5) ?? '09:00';
    const [hours, minutes] = last.split(':').map(Number);
    const end = `${String(Math.min(23, hours + 1)).padStart(2, '0')}:${String(minutes).padStart(2, '0')}`;

    this.dialog
      .open<BlockDialogComponent, BlockDialogData, SaveBlockRequest>(BlockDialogComponent, {
        width: '440px',
        data: {
          block,
          areas: this.areas(),
          tasks: this.tasks(),
          routines: this.routines(),
          habits: this.habits(),
          start: last,
          end
        }
      })
      .afterClosed()
      .subscribe(request => {
        if (!request) return;
        this.run(block ? this.days.updateBlock(block.id, request) : this.days.addBlock(this.date(), request));
      });
  }

  protected remove(block: DayBlock): void {
    this.confirm('Eliminar bloque', `Se eliminará «${block.title}» del horario.`, 'Eliminar', true).subscribe(() =>
      this.run(this.days.deleteBlock(block.id))
    );
  }

  private askHabit(habitId: number): void {
    const habit = this.habits().find(h => h.id === habitId);
    if (!habit) return;

    this.confirm('¿Marco también el hábito?', `«${habit.name}», hecho hoy.`, 'Sí, marcar')
      .pipe(switchMap(() => this.habitService.toggleLog(habitId, { date: this.today(), completed: true })))
      .subscribe({ error: () => this.notify('No se pudo marcar el hábito.') });
  }

  private confirm(title: string, message: string, confirmText: string, destructive = false) {
    return this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '420px',
        data: { title, message, confirmText, destructive }
      })
      .afterClosed()
      .pipe(filter(confirmed => confirmed === true));
  }

  private run(action$: Observable<unknown>, after?: () => void): void {
    this.busy.set(true);
    action$.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => {
        this.load();
        after?.();
      },
      error: (error: HttpErrorResponse) => this.notify(error.error?.error ?? 'No se pudo guardar el cambio.')
    });
  }

  private notify(message: string): void {
    this.snackBar.open(message, 'Cerrar', { duration: 5000 });
  }
}
