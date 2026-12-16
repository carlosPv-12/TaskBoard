import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  AddSessionExerciseRequest,
  CreateWorkoutSessionRequest,
  CreateWorkoutSetRequest,
  FinishSessionRequest,
  SessionExercise,
  SessionSummary,
  StartSessionRequest,
  UpdateWorkoutSessionRequest,
  WorkoutSession,
  WorkoutSet
} from '../models/workout-session.models';
import { ExerciseProgressPoint } from '../models/progress.models';

@Injectable({ providedIn: 'root' })
export class WorkoutSessionService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/WorkoutSessions`;

  // ── Sesiones ────────────────────────────────────────────
  /** Lista ligera para el calendario (sin ejercicios). */
  getAll(): Observable<WorkoutSession[]> {
    return this.http.get<WorkoutSession[]>(this.baseUrl);
  }

  /** Detalle completo con ejercicios y series. */
  getById(id: number): Observable<WorkoutSession> {
    return this.http.get<WorkoutSession>(`${this.baseUrl}/${id}`);
  }

  create(request: CreateWorkoutSessionRequest): Observable<WorkoutSession> {
    return this.http.post<WorkoutSession>(this.baseUrl, request);
  }

  /** Empieza un entreno en curso. 409 si ya hay uno (con activeSessionId en el cuerpo). */
  start(request: StartSessionRequest): Observable<WorkoutSession> {
    return this.http.post<WorkoutSession>(`${this.baseUrl}/start`, request);
  }

  /** El entreno en curso, o null si no hay (la API responde 204). */
  getActive(): Observable<WorkoutSession | null> {
    return this.http.get<WorkoutSession | null>(`${this.baseUrl}/active`);
  }

  finish(id: number, request: FinishSessionRequest): Observable<SessionSummary> {
    return this.http.post<SessionSummary>(`${this.baseUrl}/${id}/finish`, request);
  }

  getSummary(id: number): Observable<SessionSummary> {
    return this.http.get<SessionSummary>(`${this.baseUrl}/${id}/summary`);
  }

  update(id: number, request: UpdateWorkoutSessionRequest): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${id}`, request);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }

  /** Suma los ejercicios de otra rutina al entreno. Devuelve el entreno completo actualizado. */
  addRoutine(sessionId: number, routineId: number): Observable<WorkoutSession> {
    return this.http.post<WorkoutSession>(`${this.baseUrl}/${sessionId}/routines`, { routineId });
  }

  // ── Ejercicios de una sesión ───────────────────────────
  addExercise(sessionId: number, request: AddSessionExerciseRequest): Observable<SessionExercise> {
    return this.http.post<SessionExercise>(`${this.baseUrl}/${sessionId}/exercises`, request);
  }

  removeExercise(sessionId: number, sessionExerciseId: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}`);
  }

  // ── Series ──────────────────────────────────────────────
  addSet(sessionId: number, sessionExerciseId: number, request: CreateWorkoutSetRequest): Observable<WorkoutSet> {
    return this.http.post<WorkoutSet>(
      `${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}/sets`,
      request
    );
  }

  deleteSet(sessionId: number, sessionExerciseId: number, setId: number): Observable<void> {
    return this.http.delete<void>(
      `${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}/sets/${setId}`
    );
  }

  // ── Progreso ────────────────────────────────────────────
  getProgress(exerciseId: number): Observable<ExerciseProgressPoint[]> {
    return this.http.get<ExerciseProgressPoint[]>(`${this.baseUrl}/progress/${exerciseId}`);
  }
}