import { Injectable, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, filter, map, of, switchMap } from 'rxjs';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../shared/components/confirm-dialog/confirm-dialog.component';
import { todayIso } from '../../shared/utils/local-date';
import { DayBlock } from './day.models';
import { DayService } from './day.service';

/** Preguntas para marcar el bloque de hoy. Nunca se marca nada sin un «sí». */
@Injectable({ providedIn: 'root' })
export class DayPromptsService {
  private readonly days = inject(DayService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  /** Tras terminar un entreno: el bloque de gimnasio de hoy de alguna de esas rutinas (o sin rutina). */
  afterWorkout(routineIds: readonly number[]): void {
    this.ask(b => b.kind === 'Gym' && (b.routineId === null || routineIds.includes(b.routineId)));
  }

  /** Tras marcar un hábito hoy. */
  afterHabit(habitId: number): void {
    this.ask(b => b.habitId === habitId);
  }

  private ask(matches: (block: DayBlock) => boolean): void {
    this.days
      .get(todayIso())
      .pipe(
        map(day => day.blocks.find(b => (b.status === 'Pending' || b.status === 'InProgress') && matches(b))),
        // Si no se puede consultar el horario, no se molesta: lo principal ya está guardado
        catchError(() => of(undefined)),
        filter((block): block is DayBlock => block !== undefined),
        switchMap(block =>
          this.dialog
            .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
              width: '420px',
              data: {
                title: '¿Marco el bloque como hecho?',
                message: `${block.start.slice(0, 5)} · ${block.title}`,
                confirmText: 'Sí, hecho'
              }
            })
            .afterClosed()
            .pipe(
              filter(confirmed => confirmed === true),
              switchMap(() => this.days.setStatus(block.id, 'Done'))
            )
        )
      )
      .subscribe({
        error: () => this.snackBar.open('No se pudo marcar el bloque.', 'Cerrar', { duration: 4000 })
      });
  }
}
