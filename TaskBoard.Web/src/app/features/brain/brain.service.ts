import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, effect, inject, signal, untracked } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/auth/auth.service';

export interface BrainMilestone {
  text: string;
  date: string;
  daysLeft: number;
}

export interface BrainOverview {
  connected: boolean;
  syncedAt: string | null;
  syncFailing: boolean;
  status: {
    now: string | null;
    questions: string[];
    lastLog: string | null;
    milestones: BrainMilestone[];
    pendingCaptures: number;
    links: BrainNoteRef[];
  } | null;
}

export interface BrainNoteRef {
  path: string;
  title: string;
  folder: string;
}

export interface BrainSearchResult extends BrainNoteRef {
  snippet: string;
}

export interface BrainNote {
  path: string;
  title: string;
  content: string;
  updatedAt: string;
  links: BrainNoteRef[];
}

export interface BrainCapture {
  id: number;
  type: string;
  text: string;
  link: string | null;
  createdAt: string;
  pending: boolean;
}

export const CAPTURE_TYPES = [
  { value: 'idea', label: 'Idea' },
  { value: 'nota-para-claude', label: 'Nota para Claude' },
  { value: 'aprendi', label: 'Aprendí' },
  { value: 'enlace', label: 'Enlace' },
  { value: 'tarea', label: 'Tarea' },
  { value: 'gasto', label: 'Gasto' }
] as const;

const CONNECTED_KEY = 'tb.brain';

@Injectable({ providedIn: 'root' })
export class BrainService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly url = `${environment.apiUrl}/brain`;

  /** ¿Esta cuenta tiene cerebro? Se recuerda para que «+ Idea» funcione sin conexión. */
  readonly connected = signal(false);

  constructor() {
    effect(() => {
      const email = this.auth.isAuthenticated() ? this.auth.email() : null;
      untracked(() => {
        this.connected.set(!!email && localStorage.getItem(CONNECTED_KEY) === email);
        if (email) this.status().subscribe({ error: () => {} });
      });
    });
  }

  status(): Observable<BrainOverview> {
    return this.http.get<BrainOverview>(`${this.url}/status`).pipe(
      tap(overview => {
        this.connected.set(overview.connected);
        if (overview.connected) localStorage.setItem(CONNECTED_KEY, this.auth.email() ?? '');
        else localStorage.removeItem(CONNECTED_KEY);
      })
    );
  }

  search(q: string): Observable<BrainSearchResult[]> {
    return this.http.get<BrainSearchResult[]>(`${this.url}/search`, { params: new HttpParams().set('q', q) });
  }

  note(path: string): Observable<BrainNote> {
    return this.http.get<BrainNote>(`${this.url}/note`, { params: new HttpParams().set('path', path) });
  }

  captures(): Observable<BrainCapture[]> {
    return this.http.get<BrainCapture[]>(`${this.url}/captures`);
  }

  capture(request: { text: string; type: string; link: string | null; clientId: string }): Observable<BrainCapture> {
    return this.http.post<BrainCapture>(`${this.url}/captures`, request);
  }

  sync(): Observable<void> {
    return this.http.post<void>(`${this.url}/sync`, {});
  }
}
