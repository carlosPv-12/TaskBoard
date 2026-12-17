import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { parseIsoDate } from '../../shared/utils/local-date';
import { BrainOverview, BrainService } from './brain.service';
import { MarkdownComponent } from './markdown.component';

@Component({
  selector: 'app-brain-today',
  imports: [DatePipe, MatButtonModule, MatIconModule, MatProgressBarModule, MarkdownComponent],
  template: `
    @if (failed()) {
      <div class="state">
        <mat-icon>cloud_off</mat-icon><p>No se pudo cargar el cerebro.</p>
        <button mat-stroked-button type="button" (click)="load()">Reintentar</button>
      </div>
    } @else if (overview(); as data) {
      @if (!data.connected) {
        <div class="state"><mat-icon>link_off</mat-icon><p>Cerebro sin conectar</p></div>
      } @else {
        @if (data.status; as status) {
          <section class="panel">
            <h2>Ahora</h2>
            @if (status.now) { <app-markdown [content]="status.now" [links]="status.links" /> } @else { <p class="meta">Sin nota todavía.</p> }
          </section>
          @if (status.questions.length) {
            <section class="panel">
              <h2>Lo que Claude te ha preguntado</h2>
              <ul>
                @for (question of status.questions; track $index) { <li>{{ question }}</li> }
              </ul>
            </section>
          }
          @if (status.lastLog) {
            <section class="panel"><h2>Última entrada de la bitácora</h2><app-markdown [content]="status.lastLog" [links]="status.links" /></section>
          }
          @if (status.milestones.length) {
            <section class="panel">
              <h2>Próximos hitos</h2>
              <ul class="milestones">
                @for (item of status.milestones; track $index) {
                  <li>
                    <span>{{ item.text }}<span class="meta">{{ date(item.date) | date: 'd MMM y' }}</span></span>
                    <strong>{{ item.daysLeft === 0 ? 'hoy' : item.daysLeft + ' d' }}</strong>
                  </li>
                }
              </ul>
            </section>
          }
        }
        <footer>
          <span class="meta">
            {{ syncedText() }}
            @if (data.syncFailing) { · el último intento ha fallado }
          </span>
          <button mat-button type="button" (click)="sync()" [disabled]="syncing()"><mat-icon>sync</mat-icon>Sincronizar</button>
        </footer>
      }
    } @else {
      <mat-progress-bar mode="indeterminate" />
    }
  `,
  styleUrl: './brain.scss'
})
export class BrainTodayComponent {
  private readonly brain = inject(BrainService);
  private readonly snackBar = inject(MatSnackBar);

  readonly overview = signal<BrainOverview | null>(null);
  readonly failed = signal(false);
  readonly syncing = signal(false);
  protected readonly date = parseIsoDate;

  protected readonly syncedText = computed(() => {
    const at = this.overview()?.syncedAt;
    if (!at) return 'Aún sin sincronizar';
    const minutes = Math.floor((Date.now() - Date.parse(at)) / 60_000);
    return minutes < 1 ? 'Sincronizado ahora mismo' : `Sincronizado hace ${minutes} min`;
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.failed.set(false);
    this.brain.status().subscribe({ next: o => this.overview.set(o), error: () => this.failed.set(true) });
  }

  protected sync(): void {
    this.syncing.set(true);
    this.brain.sync().subscribe({
      next: () => {
        this.syncing.set(false);
        this.load();
      },
      error: error => {
        this.syncing.set(false);
        this.snackBar.open(error.error?.error ?? 'No se pudo sincronizar.', 'OK', { duration: 4000 });
      }
    });
  }
}
