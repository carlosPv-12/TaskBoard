import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { DashboardLayout, WidgetType } from './home.models';

@Injectable({ providedIn: 'root' })
export class HomeService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/home`;

  layout(): Observable<DashboardLayout> {
    return this.http.get<DashboardLayout>(`${this.url}/layout`);
  }

  save(layout: DashboardLayout): Observable<DashboardLayout> {
    return this.http.put<DashboardLayout>(`${this.url}/layout`, layout);
  }

  widget<T>(type: WidgetType, areaId?: number | null): Observable<T> {
    const params = areaId ? new HttpParams().set('areaId', areaId) : undefined;
    return this.http.get<T>(`${this.url}/widgets/${type}`, { params });
  }
}
