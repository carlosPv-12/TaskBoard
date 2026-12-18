import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { cachedGet } from '../../../core/offline/durable-json';
import { ROUTINES_KEY } from '../offline/offline-gym.service';
import { environment } from '../../../../environments/environment';
import { CreateRoutineRequest, Routine, UpdateRoutineRequest } from '../models/routine.models';

@Injectable({ providedIn: 'root' })
export class RoutineService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/Routines`;

  getAll(): Observable<Routine[]> {
    return cachedGet(ROUTINES_KEY, this.http.get<Routine[]>(this.baseUrl));
  }

  create(request: CreateRoutineRequest): Observable<Routine> {
    return this.http.post<Routine>(this.baseUrl, request);
  }

  update(id: number, request: UpdateRoutineRequest): Observable<Routine> {
    return this.http.put<Routine>(`${this.baseUrl}/${id}`, request);
  }

  /** Archivar oculta la rutina sin tocar el historial; archived = false la recupera. */
  archive(id: number, archived: boolean): Observable<Routine> {
    return this.http.put<Routine>(`${this.baseUrl}/${id}/archive`, { archived });
  }

  /** 409 Conflict si la rutina ya se usó en alguna sesión. */
  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }
}