import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';

export type FinishedAnswer = 'done' | 'more' | 'stop';

/** El tiempo previsto del bloque ya se ha cumplido. Cerrar sin responder no marca nada. */
@Component({
  selector: 'app-finished-dialog',
  imports: [MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>¿Has terminado?</h2>
    <mat-dialog-content>
      <p>Ya llevas el tiempo previsto de «{{ data.title }}».</p>
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-flat-button type="button" mat-dialog-close="done">Sí, terminar</button>
      <button mat-stroked-button type="button" mat-dialog-close="more">Necesito 15 min más</button>
      <button mat-button type="button" mat-dialog-close="stop">Lo dejo aquí</button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-actions { display: flex; flex-direction: column; align-items: stretch; gap: 8px; }
    mat-dialog-actions button { margin: 0; }
  `
})
export class FinishedDialogComponent {
  protected readonly data = inject<{ title: string }>(MAT_DIALOG_DATA);
}
