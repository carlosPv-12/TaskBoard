import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { BlockStatus } from '../day/day.models';

export interface ActiveTimer {
  entryId: number;
  startedAt: string;
  title: string;
  taskId: number | null;
  blockId: number | null;
  blockStatus: BlockStatus | null;
  plannedMinutes: number | null;
  closedSeconds: number;
}

/** Horas de Madrid, "yyyy-MM-ddTHH:mm". */
export interface RegisterTimeRequest {
  taskId?: number;
  blockId?: number;
  start: string;
  end: string;
  note: string | null;
}

@Injectable({ providedIn: 'root' })
export class TimeService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/time`;

  active(): Observable<ActiveTimer | null> {
    return this.http.get<ActiveTimer | null>(`${this.url}/active`).pipe(map(active => active ?? null));
  }

  /** Solo hay un cronómetro: devuelve los nombres de los que se han parado. */
  start(target: { taskId?: number; blockId?: number }): Observable<{ entryId: number; stopped: string[] }> {
    return this.http.post<{ entryId: number; stopped: string[] }>(`${this.url}/start`, target);
  }

  stop(): Observable<void> {
    return this.http.post<void>(`${this.url}/stop`, {});
  }

  register(request: RegisterTimeRequest): Observable<unknown> {
    return this.http.post(this.url, request);
  }

  update(id: number, request: RegisterTimeRequest): Observable<void> {
    return this.http.put<void>(`${this.url}/${id}`, request);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}
