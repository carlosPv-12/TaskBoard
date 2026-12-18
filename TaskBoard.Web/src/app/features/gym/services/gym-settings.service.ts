import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CACHE_PREFIX, cachedGet, readJson, writeJson } from '../../../core/offline/durable-json';
import { DEFAULT_REST, RestSettings, restFor } from '../utils/rest-defaults';

export interface GymSettings {
  gymHabitId: number | null;
  restBasicSeconds: number;
  restOtherSeconds: number;
}

const SETTINGS_KEY = `${CACHE_PREFIX}gym_settings`;

/** Ajustes del gimnasio. Se guardan también en el móvil: el descanso por defecto sirve sin conexión. */
@Injectable({ providedIn: 'root' })
export class GymSettingsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/gym/settings`;

  private readonly cached = readJson<GymSettings>(SETTINGS_KEY);
  readonly rest = signal<RestSettings>(
    this.cached ? { basic: this.cached.restBasicSeconds, other: this.cached.restOtherSeconds } : DEFAULT_REST
  );

  get(): Observable<GymSettings> {
    return cachedGet(SETTINGS_KEY, this.http.get<GymSettings>(this.url)).pipe(tap(s => this.apply(s)));
  }

  save(settings: GymSettings): Observable<GymSettings> {
    return this.http.put<GymSettings>(this.url, settings).pipe(
      tap(saved => {
        writeJson(SETTINGS_KEY, saved);
        this.apply(saved);
      })
    );
  }

  /** Para los entrenos: el descanso que toca tras una serie de este ejercicio. */
  restFor(item: { restSeconds: number | null; exerciseName: string }): number {
    return restFor(item, this.rest());
  }

  private apply(s: GymSettings): void {
    this.rest.set({ basic: s.restBasicSeconds ?? DEFAULT_REST.basic, other: s.restOtherSeconds ?? DEFAULT_REST.other });
  }
}
