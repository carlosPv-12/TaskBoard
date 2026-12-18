import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { cachedGet } from '../../../core/offline/durable-json';
import { CATALOG_KEY } from '../offline/offline-gym.service';
import { environment } from '../../../../environments/environment';
import {
  CreateExerciseRequest,
  Exercise,
  ExerciseClassification,
  ExerciseOverview,
  UpdateExerciseRequest
} from '../models/exercise.models';

@Injectable({ providedIn: 'root' })
export class ExerciseService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/Exercises`;

  getAll(): Observable<Exercise[]> {
    return cachedGet(CATALOG_KEY, this.http.get<Exercise[]>(this.baseUrl));
  }

  overview(): Observable<ExerciseOverview[]> {
    return this.http.get<ExerciseOverview[]>(`${this.baseUrl}/overview`);
  }

  /** Con dryRun = true solo devuelve lo que cambiaría. */
  autoClassify(dryRun: boolean): Observable<ExerciseClassification[]> {
    return this.http.post<ExerciseClassification[]>(`${this.baseUrl}/auto-classify`, null, { params: { dryRun } });
  }

  create(request: CreateExerciseRequest): Observable<Exercise> {
    return this.http.post<Exercise>(this.baseUrl, request);
  }

  update(id: number, request: UpdateExerciseRequest): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${id}`, request);
  }

  /** 409 Conflict si el ejercicio está en alguna rutina o entreno. */
  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }
}