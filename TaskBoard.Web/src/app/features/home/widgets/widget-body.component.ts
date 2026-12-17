import { Component, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { DashboardWidget } from '../home.models';
import { BodyWidgetComponent } from './body-widget.component';
import { BrainWidgetComponent } from './brain-widget.component';
import { GymWidgetComponent } from './gym-widget.component';
import { HabitsWidgetComponent } from './habits-widget.component';
import { PlanWidgetComponent } from './plan-widget.component';
import { TasksWidgetComponent } from './tasks-widget.component';
import { TimerWidgetComponent } from './timer-widget.component';
import { TodayWidgetComponent } from './today-widget.component';

/** El contenido según el tipo: lo usan Inicio y la vista previa del catálogo. */
@Component({
  selector: 'app-widget-body',
  imports: [
    MatButtonModule, MatIconModule, BodyWidgetComponent, BrainWidgetComponent, GymWidgetComponent, HabitsWidgetComponent,
    PlanWidgetComponent, TasksWidgetComponent, TimerWidgetComponent, TodayWidgetComponent
  ],
  template: `
    @let w = widget();
    @switch (w.type) {
      @case ('today') { <app-today-widget [size]="w.size" [refresh]="refresh()" /> }
      @case ('timer') { <app-timer-widget [size]="w.size" [refresh]="refresh()" /> }
      @case ('gym') { <app-gym-widget [size]="w.size" [refresh]="refresh()" /> }
      @case ('habits') { <app-habits-widget [size]="w.size" [refresh]="refresh()" /> }
      @case ('tasks') { <app-tasks-widget [size]="w.size" [settings]="w.settings" [refresh]="refresh()" /> }
      @case ('plan') { <app-plan-widget [size]="w.size" [refresh]="refresh()" /> }
      @case ('body') { <app-body-widget [size]="w.size" [refresh]="refresh()" /> }
      @case ('brain') { <app-brain-widget [size]="w.size" [refresh]="refresh()" /> }
      @case ('ask') {
        <a mat-stroked-button href="https://claude.ai" target="_blank" rel="noopener">
          <mat-icon>open_in_new</mat-icon>Abrir Claude
        </a>
      }
    }
  `,
  styles: ':host { display: block; min-width: 0; }'
})
export class WidgetBodyComponent {
  readonly widget = input.required<DashboardWidget>();
  readonly refresh = input(0);
}
