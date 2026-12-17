import { Component } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { WIDGETS } from './home.models';
import { WidgetBodyComponent } from './widgets/widget-body.component';

/** Catálogo: cada widget con su vista previa (con los datos de verdad). Devuelve el tipo elegido. */
@Component({
  selector: 'app-add-widget-dialog',
  imports: [MatDialogModule, MatButtonModule, MatIconModule, WidgetBodyComponent],
  template: `
    <h2 mat-dialog-title>Añadir widget</h2>
    <mat-dialog-content>
      @for (meta of widgets; track meta.type) {
        <section>
          <header>
            <mat-icon>{{ meta.icon }}</mat-icon>
            <span class="names"><strong>{{ meta.name }}</strong><span>{{ meta.description }}</span></span>
            <button mat-stroked-button type="button" [mat-dialog-close]="meta.type"
              [aria-label]="'Añadir ' + meta.name">Añadir</button>
          </header>
          <div class="preview" inert>
            <app-widget-body [widget]="{ id: 'preview', type: meta.type, size: meta.sizes[0] === 'L' ? 'M' : meta.sizes[0] }" />
          </div>
        </section>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cerrar</button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-content { display: flex; flex-direction: column; gap: 14px; }
    section { border-radius: 14px; background: var(--tb-fill); padding: 10px 12px; }
    header { display: flex; align-items: center; gap: 10px; }
    .names { display: flex; flex: 1; flex-direction: column; min-width: 0; }
    .names span { font-size: 12px; color: var(--tb-ink-2); }
    .preview { max-height: 110px; margin-top: 8px; overflow: hidden; padding: 10px; border-radius: 10px; background: var(--tb-panel); }
  `
})
export class AddWidgetDialogComponent {
  protected readonly widgets = WIDGETS;
}
