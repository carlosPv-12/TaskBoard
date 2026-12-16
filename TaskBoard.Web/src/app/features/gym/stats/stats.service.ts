import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { BodyStats, ExerciseStats, MuscleStats, OverviewStats } from './stats.models';

@Injectable({ providedIn: 'root' })
export class GymStatsService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/gym/stats`;

  overview(weeks = 12): Observable<OverviewStats> {
    return this.http.get<OverviewStats>(`${this.baseUrl}/overview`, { params: { weeks } });
  }

  exercise(id: number): Observable<ExerciseStats> {
    return this.http.get<ExerciseStats>(`${this.baseUrl}/exercise/${id}`);
  }

  muscles(weeks = 8): Observable<MuscleStats> {
    return this.http.get<MuscleStats>(`${this.baseUrl}/muscles`, { params: { weeks } });
  }

  body(): Observable<BodyStats> {
    return this.http.get<BodyStats>(`${this.baseUrl}/body`);
  }
}
