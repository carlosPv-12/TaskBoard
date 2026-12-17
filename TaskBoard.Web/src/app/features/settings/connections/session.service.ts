import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';

export interface SessionDevice {
  id: number;
  name: string;
  device: string | null;
  lastSeen: string;
  current: boolean;
}

export interface SecurityEvent {
  at: string;
  type: string;
  device: string | null;
  ip: string | null;
}

export interface Sessions {
  devices: SessionDevice[];
  events: SecurityEvent[];
}

@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/sessions`;

  getAll(): Observable<Sessions> {
    return this.http.get<Sessions>(this.url);
  }

  close(id: number): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  closeAll(): Observable<void> {
    return this.http.post<void>(`${this.url}/close-all`, {});
  }
}
