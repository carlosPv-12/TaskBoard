import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { BodyMeasurement, BodySummary, SaveMeasurementRequest, UserProfile } from './body.models';

@Injectable({ providedIn: 'root' })
export class BodyService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/Body`;

  getProfile(): Observable<UserProfile> {
    return this.http.get<UserProfile>(`${this.baseUrl}/profile`);
  }

  saveProfile(profile: UserProfile): Observable<UserProfile> {
    return this.http.put<UserProfile>(`${this.baseUrl}/profile`, profile);
  }

  getMeasurements(): Observable<BodyMeasurement[]> {
    return this.http.get<BodyMeasurement[]>(`${this.baseUrl}/measurements`);
  }

  /** Si ya hay medidas ese día, el servidor las sustituye. */
  addMeasurement(request: SaveMeasurementRequest): Observable<BodyMeasurement> {
    return this.http.post<BodyMeasurement>(`${this.baseUrl}/measurements`, request);
  }

  updateMeasurement(id: number, request: SaveMeasurementRequest): Observable<BodyMeasurement> {
    return this.http.put<BodyMeasurement>(`${this.baseUrl}/measurements/${id}`, request);
  }

  deleteMeasurement(id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/measurements/${id}`);
  }

  getSummary(): Observable<BodySummary> {
    return this.http.get<BodySummary>(`${this.baseUrl}/summary`);
  }
}
