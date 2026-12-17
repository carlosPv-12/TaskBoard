import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { BrainNote, BrainService } from './brain.service';
import { MarkdownComponent } from './markdown.component';

@Component({
  selector: 'app-brain-note',
  imports: [MatButtonModule, MatIconModule, MatProgressBarModule, MarkdownComponent],
  template: `
    @if (failed()) {
      <div class="state"><mat-icon>description</mat-icon><p>Esa nota no está en el cerebro.</p></div>
    } @else if (note(); as note) {
      <section class="panel">
        <span class="meta">{{ note.path }}</span>
        <app-markdown [content]="note.content" [links]="note.links" />
      </section>
      <a mat-stroked-button [href]="obsidian()"><mat-icon>open_in_new</mat-icon>Abrir en Obsidian</a>
    } @else {
      <mat-progress-bar mode="indeterminate" />
    }
  `,
  styleUrl: './brain.scss'
})
export class BrainNoteComponent {
  /** Parámetro ?path= */
  readonly path = input<string>('');
  private readonly brain = inject(BrainService);
  private readonly sanitizer = inject(DomSanitizer);

  readonly note = signal<BrainNote | null>(null);
  readonly failed = signal(false);

  /** La URL la construye la app (no la nota), con la ruta codificada. */
  protected readonly obsidian = computed(() =>
    this.sanitizer.bypassSecurityTrustUrl(
      `obsidian://open?vault=${encodeURIComponent('Cerebro 2027')}&file=${encodeURIComponent(this.note()?.path ?? '')}`
    )
  );

  constructor() {
    effect(() => {
      const path = this.path();
      untracked(() => {
        this.note.set(null);
        this.failed.set(false);
        this.brain.note(path).subscribe({
          next: note => this.note.set(note),
          error: () => this.failed.set(true)
        });
      });
    });
  }
}
