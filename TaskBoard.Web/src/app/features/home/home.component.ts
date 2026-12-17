import { CdkDrag, CdkDragDrop, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSnackBar } from '@angular/material/snack-bar';
import { TaskService } from '../tasks/task.service';
import { Area } from '../tasks/task.models';
import { AddWidgetDialogComponent } from './add-widget-dialog.component';
import { DashboardWidget, WIDGETS, WidgetSize, WidgetType } from './home.models';
import { HomeService } from './home.service';
import { WidgetBodyComponent } from './widgets/widget-body.component';

const LONG_PRESS_MS = 550;

@Component({
  selector: 'app-home',
  imports: [
    CdkDrag, CdkDropList, DatePipe, MatButtonModule, MatIconModule, MatMenuModule, WidgetBodyComponent
  ],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
  host: { '(document:visibilitychange)': 'onVisibility()' }
})
export class HomeComponent {
  private readonly home = inject(HomeService);
  private readonly taskService = inject(TaskService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  readonly widgets = signal<DashboardWidget[] | null>(null);
  readonly failed = signal(false);
  readonly editing = signal(false);
  readonly refresh = signal(0);
  readonly areas = signal<Area[]>([]);
  protected readonly today = new Date();

  private press?: { timer: ReturnType<typeof setTimeout>; x: number; y: number };

  constructor() {
    this.load();
  }

  load(): void {
    this.failed.set(false);
    this.home.layout().subscribe({
      next: layout => this.widgets.set(layout.widgets),
      error: () => this.failed.set(true)
    });
  }

  protected onVisibility(): void {
    if (document.visibilityState === 'visible') this.refresh.update(n => n + 1);
  }

  protected meta(type: WidgetType) {
    return WIDGETS.find(w => w.type === type)!;
  }

  protected edit(): void {
    this.editing.set(true);
    if (!this.areas().length) this.taskService.getAreas().subscribe(areas => this.areas.set(areas));
  }

  // ── Pulsación larga para entrar en modo edición ──
  protected pressStart(event: PointerEvent): void {
    this.pressEnd();
    // Sobre un botón o un enlace, mantener pulsado no es pedir editar
    if (this.editing() || (event.target as Element).closest('a, button')) return;
    this.press = { x: event.clientX, y: event.clientY, timer: setTimeout(() => this.edit(), LONG_PRESS_MS) };
  }

  protected pressMove(event: PointerEvent): void {
    if (this.press && Math.hypot(event.clientX - this.press.x, event.clientY - this.press.y) > 10) this.pressEnd();
  }

  protected pressEnd(): void {
    clearTimeout(this.press?.timer);
    this.press = undefined;
  }

  // ── Cambios del diseño: se guardan al momento ──
  protected drop(event: CdkDragDrop<unknown>): void {
    const widgets = [...this.widgets()!];
    moveItemInArray(widgets, event.previousIndex, event.currentIndex);
    this.save(widgets);
  }

  protected resize(widget: DashboardWidget, size: WidgetSize): void {
    this.save(this.widgets()!.map(w => (w.id === widget.id ? { ...w, size } : w)));
  }

  protected setArea(widget: DashboardWidget, areaId: number | null): void {
    this.save(this.widgets()!.map(w => (w.id === widget.id ? { ...w, settings: { areaId } } : w)));
  }

  protected remove(widget: DashboardWidget): void {
    this.save(this.widgets()!.filter(w => w.id !== widget.id));
  }

  protected add(): void {
    this.dialog
      .open<AddWidgetDialogComponent, void, WidgetType>(AddWidgetDialogComponent, { width: '440px', maxWidth: '94vw' })
      .afterClosed()
      .subscribe(type => {
        if (!type) return;
        const id = `${type}-${Date.now().toString(36)}`;
        this.save([...this.widgets()!, { id, type, size: this.meta(type).sizes[0] }]);
      });
  }

  private save(widgets: DashboardWidget[]): void {
    this.widgets.set(widgets);
    this.home.save({ version: 1, widgets }).subscribe({
      error: error => {
        this.snackBar.open(error.error?.error ?? 'No se pudo guardar el diseño.', 'OK', { duration: 4000 });
        this.load();
      }
    });
  }
}
