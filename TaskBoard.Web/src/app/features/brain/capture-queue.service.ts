import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { BrainService } from './brain.service';

export interface QueuedCapture {
  clientId: string;
  text: string;
  type: string;
  link: string | null;
  at: string;
  /** El servidor la ha rechazado: no se reintenta sola. */
  error?: string;
}

/** Sin conexión, las capturas esperan en el dispositivo y se envían solas al volver. */
@Injectable({ providedIn: 'root' })
export class CaptureQueueService {
  private readonly brain = inject(BrainService);
  private readonly auth = inject(AuthService);
  private flushing = false;

  readonly items = signal<QueuedCapture[]>([]);
  readonly pending = computed(() => this.items().length);

  constructor() {
    // Cada cuenta tiene su cola
    effect(() => {
      const key = this.key();
      untracked(() => {
        this.items.set(key ? JSON.parse(localStorage.getItem(key) ?? '[]') : []);
        void this.flush();
      });
    });
    window.addEventListener('online', () => void this.flush());
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible') void this.flush();
    });
    setInterval(() => void this.flush(), 60_000);
  }

  /** «sent» si llegó, «queued» si se enviará luego. Si el servidor la rechaza, falla. */
  async submit(text: string, type: string, link: string | null): Promise<'sent' | 'queued'> {
    const capture: QueuedCapture = {
      clientId: crypto.randomUUID(),
      text,
      type,
      link,
      at: new Date().toISOString()
    };
    try {
      await firstValueFrom(this.brain.capture(capture));
      return 'sent';
    } catch (error) {
      if (!retriable(error)) throw error;
      this.save([...this.items(), capture]);
      return 'queued';
    }
  }

  remove(clientId: string): void {
    this.save(this.items().filter(c => c.clientId !== clientId));
  }

  async flush(): Promise<void> {
    if (this.flushing || !this.key() || !navigator.onLine) return;
    this.flushing = true;
    try {
      for (const capture of this.items().filter(c => !c.error)) {
        try {
          await firstValueFrom(this.brain.capture(capture));
          this.remove(capture.clientId);
        } catch (error) {
          if (retriable(error)) break;
          const message = (error as HttpErrorResponse).error?.error ?? 'El servidor no la ha aceptado.';
          this.save(this.items().map(c => (c.clientId === capture.clientId ? { ...c, error: message } : c)));
        }
      }
    } finally {
      this.flushing = false;
    }
  }

  private key(): string | null {
    return this.auth.isAuthenticated() ? `tb.captures.${this.auth.email()}` : null;
  }

  private save(items: QueuedCapture[]): void {
    this.items.set(items);
    const key = this.key();
    if (key) localStorage.setItem(key, JSON.stringify(items));
  }
}

/** Sin red, servidor caído, GitHub caído, sesión caducada o demasiadas peticiones. */
function retriable(error: unknown): boolean {
  const status = (error as HttpErrorResponse).status;
  return status === 0 || status === 401 || status === 429 || status >= 500;
}
