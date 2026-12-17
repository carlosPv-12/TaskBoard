import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, debounceTime, of, switchMap } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { BrainSearchResult, BrainService } from './brain.service';

@Component({
  selector: 'app-brain-search',
  imports: [RouterLink, MatIconModule],
  template: `
    <label class="search">
      <mat-icon>search</mat-icon>
      <input type="search" placeholder="Buscar en tus notas" aria-label="Buscar en tus notas"
        [value]="query()" (input)="query.set($any($event.target).value)" />
    </label>
    @if (results(); as list) {
      @for (result of list; track result.path) {
        <a class="panel result" routerLink="../note" [queryParams]="{ path: result.path }">
          <strong>{{ result.title }}</strong>
          <span class="meta">{{ result.folder }}</span>
          <span class="snippet">
            @for (part of parts(result.snippet); track $index) {
              @if (part.hit) {<mark>{{ part.text }}</mark>} @else {<span>{{ part.text }}</span>}
            }
          </span>
        </a>
      } @empty {
        <p class="meta">No hay coincidencias.</p>
      }
    }
  `,
  styleUrl: './brain.scss'
})
export class BrainSearchComponent {
  private readonly brain = inject(BrainService);
  readonly query = signal('');
  readonly results = signal<BrainSearchResult[] | null>(null);

  constructor() {
    toObservable(this.query)
      .pipe(
        debounceTime(300),
        switchMap(q => (q.trim() ? this.brain.search(q.trim()).pipe(catchError(() => of([]))) : of(null))),
        takeUntilDestroyed()
      )
      .subscribe(results => this.results.set(results));
  }

  /** Trocea el fragmento para resaltar las palabras buscadas, sin tildes y sin meter HTML. */
  protected parts(snippet: string): { text: string; hit: boolean }[] {
    const fold = (s: string) => s.toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '');
    const folded = fold(snippet);
    const marks = new Array<boolean>(snippet.length).fill(false);
    // Solo si quitar tildes no cambia las posiciones
    if (folded.length === snippet.length) {
      for (const word of fold(this.query()).split(/\s+/).filter(Boolean)) {
        for (let at = folded.indexOf(word); at >= 0; at = folded.indexOf(word, at + word.length)) {
          marks.fill(true, at, at + word.length);
        }
      }
    }
    const parts: { text: string; hit: boolean }[] = [];
    for (let i = 0; i < snippet.length; i++) {
      const last = parts[parts.length - 1];
      if (last && last.hit === marks[i]) last.text += snippet[i];
      else parts.push({ text: snippet[i], hit: marks[i] });
    }
    return parts;
  }
}
