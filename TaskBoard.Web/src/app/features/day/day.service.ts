import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { BlockStatus, Day, DayBlock, SaveBlockRequest } from './day.models';

@Injectable({ providedIn: 'root' })
export class DayService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/day`;

  get(date: string): Observable<Day> {
    return this.http.get<Day>(`${this.url}/${date}`);
  }

  addBlock(date: string, request: SaveBlockRequest): Observable<DayBlock> {
    return this.http.post<DayBlock>(`${this.url}/${date}/blocks`, request);
  }

  updateBlock(id: number, request: SaveBlockRequest): Observable<DayBlock> {
    return this.http.put<DayBlock>(`${this.url}/blocks/${id}`, request);
  }

  setStatus(id: number, status: BlockStatus): Observable<DayBlock> {
    return this.http.put<DayBlock>(`${this.url}/blocks/${id}/status`, { status });
  }

  deleteBlock(id: number): Observable<void> {
    return this.http.delete<void>(`${this.url}/blocks/${id}`);
  }
}
