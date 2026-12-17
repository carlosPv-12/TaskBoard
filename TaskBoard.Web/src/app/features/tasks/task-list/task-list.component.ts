import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable, filter, finalize, forkJoin, switchMap, tap } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { todayIso } from '../../../shared/utils/local-date';
import { DayService } from '../../day/day.service';
import { TaskCardComponent } from '../task-card/task-card.component';
import { TaskDialogComponent, TaskDialogData } from '../task-dialog/task-dialog.component';
import { TaskItemComponent } from '../task-item/task-item.component';
import { TaskService } from '../task.service';
import { Area, CreateTaskRequest, Task } from '../task.models';
import { totalSecondsOf } from '../task-time';

/** 'all', 'today', 'long' o el id de un área. */
type Filter = 'all' | 'today' | 'long' | number;

@Component({
  selector: 'app-task-list',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    DurationPipe,
    TaskCardComponent,
    TaskItemComponent
  ],
  templateUrl: './task-list.component.html',
  styleUrl: './task-list.component.scss'
})
export class TaskListComponent {
  private readonly taskService = inject(TaskService);
  private readonly dayService = inject(DayService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);

  // ── Estado ──────────────────────────────────────────────
  readonly tasks = signal<Task[]>([]);
  readonly areas = signal<Area[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly busyIds = signal<ReadonlySet<number>>(new Set());
  readonly filter = signal<Filter>('all');
  readonly showDone = signal(false);
  readonly now = signal(Date.now());
  /** Tareas con bloque en el horario de hoy. */
  readonly plannedToday = signal<ReadonlySet<number>>(new Set());

  // ── Estado derivado ────────────────────────────────────
  private readonly areaById = computed(() => new Map(this.areas().map(a => [a.id, a])));
  readonly pendingCount = computed(() => this.tasks().filter(t => !t.isDone).length);
  readonly runningCount = computed(() => this.tasks().filter(isRunning).length);
  readonly totalTrackedSeconds = computed(() =>
    this.tasks().reduce((sum, t) => sum + totalSecondsOf(t, this.now()), 0)
  );

  private readonly filtered = computed(() => {
    const selected = this.filter();
    const today = todayIso();
    return this.tasks()
      .filter(task => {
        if (selected === 'all') return true;
        if (selected === 'long') return task.kind !== 'Simple';
        // Hoy: lo que vence hoy o está atrasado, lo del horario y lo que está en marcha
        if (selected === 'today') {
          const planned = [task, ...task.subtasks].some(t => this.plannedToday().has(t.id));
          return planned || isRunning(task) || (task.dueDate !== null && task.dueDate <= today);
        }
        return task.areaId === selected;
      })
      .sort((a, b) => b.createdAt.localeCompare(a.createdAt));
  });

  readonly longTasks = computed(() => this.filtered().filter(t => !t.isDone && t.kind !== 'Simple'));
  readonly simpleTasks = computed(() => this.filtered().filter(t => !t.isDone && t.kind === 'Simple'));
  readonly doneTasks = computed(() => this.filtered().filter(t => t.isDone));

  readonly emptyMessage = computed(() => {
    if (this.tasks().length === 0) return 'Aún no tienes tareas. Crea la primera.';
    return this.filter() === 'today' ? 'Nada pendiente para hoy.' : 'No hay nada pendiente aquí.';
  });

  constructor() {
    this.load();

    // El reloj solo "late" mientras haya algún cronómetro en marcha
    effect(onCleanup => {
      if (this.runningCount() === 0) return;
      this.now.set(Date.now());
      const id = setInterval(() => this.now.set(Date.now()), 1000);
      onCleanup(() => clearInterval(id));
    });
  }

  // ── Carga ───────────────────────────────────────────────
  load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    forkJoin({
      tasks: this.taskService.getAll(),
      areas: this.taskService.getAreas(),
      day: this.dayService.get(todayIso())
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ tasks, areas, day }) => {
          this.plannedToday.set(new Set(day.blocks.flatMap(b => (b.taskItemId === null ? [] : [b.taskItemId]))));
          this.tasks.set(tasks);
          this.areas.set(areas);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set('No se pudieron cargar las tareas.');
          this.loading.set(false);
        }
      });
  }

  area(task: Task): Area | undefined {
    return task.areaId === null ? undefined : this.areaById().get(task.areaId);
  }

  // ── Acciones ────────────────────────────────────────────
  create(): void {
    const selected = this.filter();
    this.dialog
      .open<TaskDialogComponent, TaskDialogData, CreateTaskRequest>(TaskDialogComponent, {
        width: '460px',
        data: { areas: this.areas(), areaId: typeof selected === 'number' ? selected : null }
      })
      .afterClosed()
      .pipe(
        filter((request): request is CreateTaskRequest => request !== undefined),
        switchMap(request => this.taskService.create(request))
      )
      .subscribe({
        next: task => this.tasks.update(list => [task, ...list]),
        error: (error: HttpErrorResponse) => this.notify(error.error?.error ?? 'No se pudo crear la tarea.')
      });
  }

  toggleDone(task: Task): void {
    const request = { title: task.title, isDone: !task.isDone };
    this.run(task, this.taskService.update(task.id, request), 'No se pudo actualizar la tarea.');
  }

  rename(task: Task, title: string): void {
    const request = { title, isDone: task.isDone };
    this.run(task, this.taskService.update(task.id, request), 'No se pudo renombrar la tarea.');
  }

  startTimer(task: Task): void {
    this.run(task, this.taskService.startTimer(task.id), 'No se pudo iniciar el cronómetro.');
  }

  stopTimer(task: Task): void {
    this.run(task, this.taskService.stopTimer(task.id, task.activeEntryId!), 'No se pudo parar el cronómetro.');
  }

  remove(task: Task): void {
    const hasTime = totalSecondsOf(task, Date.now()) > 0;

    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '420px',
        data: {
          title: 'Eliminar tarea',
          message: hasTime
            ? `Se eliminará "${task.title}". Las horas registradas se conservan. Esta acción no se puede deshacer.`
            : `Se eliminará "${task.title}". Esta acción no se puede deshacer.`,
          confirmText: 'Eliminar',
          destructive: true
        }
      })
      .afterClosed()
      .pipe(filter(confirmed => confirmed === true))
      .subscribe(() => this.run(task, this.taskService.delete(task.id), 'No se pudo eliminar la tarea.'));
  }

  // ── Utilidades privadas ─────────────────────────────────
  /** Hace el cambio y vuelve a pedir la lista: el % y los tiempos los calcula el servidor. */
  private run(task: Task, action$: Observable<unknown>, failure: string): void {
    this.setBusy(task.id, true);
    action$
      .pipe(
        switchMap(() => this.taskService.getAll()),
        tap(tasks => this.tasks.set(tasks)),
        finalize(() => this.setBusy(task.id, false))
      )
      .subscribe({
        error: (error: HttpErrorResponse) => this.notify(error.error?.error ?? failure)
      });
  }

  private setBusy(taskId: number, busy: boolean): void {
    this.busyIds.update(current => {
      const next = new Set(current);
      if (busy) next.add(taskId);
      else next.delete(taskId);
      return next;
    });
  }

  private notify(message: string): void {
    this.snackBar.open(message, 'Cerrar', { duration: 4000 });
  }
}

function isRunning(task: Task): boolean {
  return task.activeEntryId !== null || task.subtasks.some(s => s.activeEntryId !== null);
}
