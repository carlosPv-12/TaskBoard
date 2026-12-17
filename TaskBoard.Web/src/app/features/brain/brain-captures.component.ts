import { DatePipe } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { BrainCapture, BrainService, CAPTURE_TYPES } from './brain.service';
import { CaptureQueueService } from './capture-queue.service';

@Component({
  selector: 'app-brain-captures',
  imports: [DatePipe, MatButtonModule, MatIconModule],
  template: `
    @for (item of queue.items(); track item.clientId) {
      <article class="panel capture">
        <span class="meta">{{ label(item.type) }} · {{ item.at | date: 'd MMM, HH:mm' }} · en cola sin enviar</span>
        <span class="text">{{ item.text || item.link }}</span>
        @if (item.error) {
          <span class="error">{{ item.error }}</span>
          <button mat-button type="button" (click)="queue.remove(item.clientId)"><mat-icon>delete</mat-icon>Descartar</button>
        }
      </article>
    }
    @for (item of captures(); track item.id) {
      <article class="panel capture">
        <span class="meta">
          {{ label(item.type) }} · {{ item.createdAt + 'Z' | date: 'd MMM, HH:mm' }} ·
          {{ item.pending ? 'pendiente' : 'procesada' }}
        </span>
        <span class="text">{{ item.text }}</span>
        @if (item.link) { <a [href]="item.link" target="_blank" rel="noopener noreferrer">{{ item.link }}</a> }
      </article>
    } @empty {
      @if (loaded() && !queue.pending()) { <p class="meta">Todavía no has apuntado nada.</p> }
    }
    @if (failed()) { <p class="meta">No se pudieron cargar las capturas enviadas.</p> }
  `,
  styleUrl: './brain.scss'
})
export class BrainCapturesComponent {
  private readonly brain = inject(BrainService);
  protected readonly queue = inject(CaptureQueueService);

  readonly captures = signal<BrainCapture[]>([]);
  readonly loaded = signal(false);
  readonly failed = signal(false);

  constructor() {
    // Al vaciarse la cola o añadirse algo, se vuelve a pedir la lista
    effect(() => {
      this.queue.pending();
      untracked(() => this.load());
    });
  }

  private load(): void {
    this.brain.captures().subscribe({
      next: list => {
        // El servidor manda UTC, a veces sin la «Z»
        this.captures.set(list.map(c => ({ ...c, createdAt: c.createdAt.replace(/Z$/, '') })));
        this.loaded.set(true);
        this.failed.set(false);
      },
      error: () => this.failed.set(true)
    });
  }

  protected label(type: string): string {
    return CAPTURE_TYPES.find(t => t.value === type)?.label ?? type;
  }
}
