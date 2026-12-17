import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, input, numberAttribute, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Observable, filter, finalize, forkJoin, switchMap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { todayIso } from '../../../shared/utils/local-date';
import { ProgressBarComponent } from '../progress-bar/progress-bar.component';
import { TaskDialogComponent, TaskDialogData } from '../task-dialog/task-dialog.component';
import { Area, CreateTaskRequest, TASK_KINDS, TASK_STATES, Task, TaskState, TimeEntry } from '../task.models';
import { TaskService } from '../task.service';
import { EntryDialogComponent, EntryDialogResult } from '../../time/entry-dialog.component';
import { TimeService } from '../../time/time.service';
import { dueLabel, sessionSecondsOf, toRequest, totalSecondsOf } from '../task-time';

/** Detalle de una tarea: progreso, pasos, registro de tiempos y notas. */
@Component({
  selector: 'app-task-detail',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    DurationPipe,
    ProgressBarComponent
  ],
  templateUrl: './task-detail.component.html',
  styleUrl: './task-detail.component.scss'
})
export class TaskDetailComponent {
  /** Parámetro de la ruta. */
  readonly id = input.required({ transform: numberAttribute });

  private readonly service = inject(TaskService);
  private readonly time = inject(TimeService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);

  readonly task = signal<Task | null>(null);
  readonly areas = signal<Area[]>([]);
  readonly entries = signal<TimeEntry[]>([]);
  readonly failed = signal(false);
  readonly busy = signal(false);
  readonly now = signal(Date.now());

  protected readonly states = TASK_STATES;
  protected readonly area = computed(() => this.areas().find(a => a.id === this.task()?.areaId));
  protected readonly kind = computed(() => TASK_KINDS.find(k => k.value === this.task()?.kind));
  protected readonly session = computed(() => {
    const task = this.task();
    return task ? sessionSecondsOf(task, this.now()) : 0;
  });
  protected readonly total = computed(() => {
    const task = this.task();
    return task ? totalSecondsOf(task, this.now()) : 0;
  });
  protected readonly due = computed(() => {
    const task = this.task();
    return task?.dueDate && !task.isDone ? dueLabel(task.dueDate, todayIso()) : null;
  });

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => this.load(id));
    });

    effect(onCleanup => {
      if (!this.task()?.activeStartedAt) return;
      this.now.set(Date.now());
      const timer = setInterval(() => this.now.set(Date.now()), 1000);
      onCleanup(() => clearInterval(timer));
    });
  }

  load(id = this.id()): void {
    this.failed.set(false);
    forkJoin({
      task: this.service.get(id),
      areas: this.service.getAreas(),
      entries: this.service.getTimeEntries(id)
    }).subscribe({
      next: ({ task, areas, entries }) => {
        this.task.set(task);
        this.areas.set(areas);
        this.entries.set(entries);
      },
      error: () => this.failed.set(true)
    });
  }

  protected setStatus(task: Task, status: TaskState): void {
    this.run(this.service.updateDetails(task.id, { ...toRequest(task), status }));
  }

  protected setPercent(task: Task, value: string): void {
    this.run(this.service.updateDetails(task.id, { ...toRequest(task), progressPercent: Number(value) }));
  }

  protected toggleSubtask(subtask: Task): void {
    this.run(this.service.update(subtask.id, { title: subtask.title, isDone: !subtask.isDone }));
  }

  protected addSubtask(task: Task, input: HTMLInputElement): void {
    const title = input.value.trim();
    if (title.length < 3) {
      this.notify('El paso necesita al menos 3 letras.');
      return;
    }
    this.run(this.service.create({ title, parentId: task.id }));
    input.value = '';
  }

  protected removeSubtask(subtask: Task): void {
    this.confirm('Eliminar paso', `Se eliminará "${subtask.title}". Las horas registradas se conservan.`)
      .subscribe(() => this.run(this.service.delete(subtask.id)));
  }

  protected toggleTimer(task: Task): void {
    this.run(
      task.activeEntryId === null
        ? this.service.startTimer(task.id)
        : this.service.stopTimer(task.id, task.activeEntryId)
    );
  }

  protected edit(task: Task): void {
    this.dialog
      .open<TaskDialogComponent, TaskDialogData, CreateTaskRequest>(TaskDialogComponent, {
        width: '460px',
        data: { task, areas: this.areas() }
      })
      .afterClosed()
      .subscribe(request => {
        if (request) this.run(this.service.updateDetails(task.id, request));
      });
  }

  /** Apunta tiempo a mano, o corrige un tramo. */
  protected editEntry(task: Task, entry?: TimeEntry): void {
    this.dialog
      .open<EntryDialogComponent, { entry?: TimeEntry }, EntryDialogResult>(EntryDialogComponent, {
        width: '400px',
        data: { entry }
      })
      .afterClosed()
      .subscribe(result => {
        if (!result) return;
        const request = { taskId: task.id, ...result };
        this.run(entry ? this.time.update(entry.id, request) : this.time.register(request));
      });
  }

  protected removeEntry(entry: TimeEntry): void {
    this.confirm('Eliminar tiempo', 'Se eliminará este tramo de tiempo.')
      .subscribe(() => this.run(this.time.delete(entry.id)));
  }

  protected remove(task: Task): void {
    this.confirm('Eliminar tarea', `Se eliminará "${task.title}" con sus pasos. Las horas registradas se conservan. No se puede deshacer.`)
      .pipe(switchMap(() => this.service.delete(task.id)))
      .subscribe({
        next: () => void this.router.navigate(['/tasks/list']),
        error: () => this.notify('No se pudo eliminar la tarea.')
      });
  }

  private confirm(title: string, message: string): Observable<boolean | undefined> {
    return this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '420px',
        data: { title, message, confirmText: 'Eliminar', destructive: true }
      })
      .afterClosed()
      .pipe(filter(confirmed => confirmed === true));
  }

  private run(action$: Observable<unknown>): void {
    this.busy.set(true);
    action$.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => this.load(),
      error: (error: HttpErrorResponse) => this.notify(error.error?.error ?? 'No se pudo guardar el cambio.')
    });
  }

  private notify(message: string): void {
    this.snackBar.open(message, 'Cerrar', { duration: 4000 });
  }
}
