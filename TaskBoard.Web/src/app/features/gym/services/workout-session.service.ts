import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, catchError, of, tap, throwError } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { cachedGet, isOfflineError } from '../../../core/offline/durable-json';
import { OfflineGymService, SESSIONS_KEY } from '../offline/offline-gym.service';
import * as ops from '../offline/session-ops';
import { todayIso } from '../../../shared/utils/local-date';
import {
  AddSessionExerciseRequest,
  CreateWorkoutSessionRequest,
  CreateWorkoutSetRequest,
  ExerciseStatus,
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
  private readonly offline = inject(OfflineGymService);
  private readonly baseUrl = `${environment.apiUrl}/WorkoutSessions`;

  // ── Sesiones ────────────────────────────────────────────
  /** Lista ligera para el calendario (sin ejercicios). */
  getAll(): Observable<WorkoutSession[]> {
    return cachedGet(SESSIONS_KEY, this.http.get<WorkoutSession[]>(this.baseUrl));
  }

  /** Detalle completo con ejercicios y series. */
  getById(id: number): Observable<WorkoutSession> {
    // El entreno guardado en el móvil manda sobre el del servidor hasta que se envíe
    if (this.offline.isLocal(id)) return of(this.offline.pending()!.session);

    return this.http.get<WorkoutSession>(`${this.baseUrl}/${id}`).pipe(
      tap(session => session.status === 'InProgress' && this.offline.remember(session)),
      catchError(error => {
        const copy = this.offline.snapshot();
        return isOfflineError(error) && copy?.id === id ? of(copy) : throwError(() => error);
      })
    );
  }

  create(request: CreateWorkoutSessionRequest): Observable<WorkoutSession> {
    return this.http.post<WorkoutSession>(this.baseUrl, request);
  }

  /** Empieza un entreno en curso. 409 si ya hay uno (con activeSessionId en el cuerpo). */
  start(request: StartSessionRequest): Observable<WorkoutSession> {
    if (this.offline.pending()) return this.offline.startLocal(request, todayIso()); // explica por qué no
    return this.http.post<WorkoutSession>(`${this.baseUrl}/start`, request).pipe(
      tap(session => this.offline.remember(session)),
      catchError(error => (isOfflineError(error) ? this.offline.startLocal(request, todayIso()) : throwError(() => error)))
    );
  }

  /** El entreno en curso, o null si no hay (la API responde 204). */
  getActive(): Observable<WorkoutSession | null> {
    // Con un entreno pendiente de enviar, el del móvil es el único que cuenta
    const pending = this.offline.pending();
    if (pending) {
      void this.offline.flush();
      return of(pending.session.status === 'InProgress' ? pending.session : null);
    }

    return this.http.get<WorkoutSession | null>(`${this.baseUrl}/active`).pipe(
      tap(session => this.offline.remember(session)),
      catchError(error => (isOfflineError(error) ? of(this.offline.snapshot()) : throwError(() => error)))
    );
  }

  /** El resumen, o null si el entreno se ha guardado en el móvil (sin conexión) y aún no hay resumen. */
  finish(id: number, request: FinishSessionRequest): Observable<SessionSummary | null> {
    const local = () => {
      this.offline.finishLocal(request);
      return of(null);
    };
    if (this.offline.isLocal(id)) return local();

    return this.http.post<SessionSummary>(`${this.baseUrl}/${id}/finish`, request).pipe(
      tap(() => this.offline.remember(null)),
      catchError(error => (isOfflineError(error) && this.offline.adopt(id) ? local() : throwError(() => error)))
    );
  }

  getSummary(id: number): Observable<SessionSummary> {
    return this.http.get<SessionSummary>(`${this.baseUrl}/${id}/summary`);
  }

  update(id: number, request: UpdateWorkoutSessionRequest): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${id}`, request);
  }

  delete(id: number): Observable<void> {
    if (this.offline.isLocal(id)) {
      this.offline.discard();
      return of(undefined);
    }
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }

  /** Suma los ejercicios de otra rutina al entreno. Devuelve el entreno completo actualizado. */
  addRoutine(sessionId: number, routineId: number): Observable<WorkoutSession> {
    if (this.offline.isLocal(sessionId)) return this.offline.addRoutine(routineId);

    return this.http.post<WorkoutSession>(`${this.baseUrl}/${sessionId}/routines`, { routineId }).pipe(
      tap(session => this.offline.remember(session)),
      catchError(error => (isOfflineError(error) && this.offline.adopt(sessionId) ? this.offline.addRoutine(routineId) : throwError(() => error)))
    );
  }

  // ── Ejercicios de una sesión ───────────────────────────
  addExercise(sessionId: number, request: AddSessionExerciseRequest): Observable<SessionExercise> {
    if (this.offline.isLocal(sessionId)) return this.offline.addExercise(request.exerciseId);

    return this.http.post<SessionExercise>(`${this.baseUrl}/${sessionId}/exercises`, request).pipe(
      tap(added => this.offline.patchSnapshot(sessionId, s => ({ ...s, exercises: [...s.exercises, added] }))),
      catchError(error => (isOfflineError(error) && this.offline.adopt(sessionId) ? this.offline.addExercise(request.exerciseId) : throwError(() => error)))
    );
  }

  removeExercise(sessionId: number, sessionExerciseId: number): Observable<void> {
    if (this.offline.isLocal(sessionId)) return this.offline.removeExercise(sessionExerciseId);

    return this.http.delete<void>(`${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}`).pipe(
      tap(() => this.offline.patchSnapshot(sessionId, s => ops.removeExercise(s, sessionExerciseId))),
      catchError(error => (isOfflineError(error) && this.offline.adopt(sessionId) ? this.offline.removeExercise(sessionExerciseId) : throwError(() => error)))
    );
  }

  /** Terminar, saltar o reabrir un ejercicio del entreno en curso. Sin conexión queda en el móvil. */
  setExerciseStatus(sessionId: number, sessionExerciseId: number, status: ExerciseStatus): Observable<SessionExercise> {
    if (this.offline.isLocal(sessionId)) return this.offline.setExerciseStatus(sessionExerciseId, status);

    return this.http
      .put<SessionExercise>(`${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}/status`, { status })
      .pipe(
        tap(updated =>
          this.offline.patchSnapshot(sessionId, s => ({
            ...s,
            exercises: s.exercises.map(e => (e.id === updated.id ? { ...e, status: updated.status, completedAt: updated.completedAt } : e))
          }))
        ),
        catchError(error =>
          isOfflineError(error) && this.offline.adopt(sessionId)
            ? this.offline.setExerciseStatus(sessionExerciseId, status)
            : throwError(() => error)
        )
      );
  }

  /** «Cambiar por otro»: el nuevo ocupa el hueco del ejercicio. Sin conexión queda en el móvil. */
  replaceExercise(sessionId: number, sessionExerciseId: number, exerciseId: number): Observable<SessionExercise> {
    if (this.offline.isLocal(sessionId)) return this.offline.replaceExercise(sessionExerciseId, exerciseId);

    return this.http
      .put<SessionExercise>(`${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}/replace`, { exerciseId })
      .pipe(
        tap(updated =>
          this.offline.patchSnapshot(sessionId, s => ({ ...s, exercises: s.exercises.map(e => (e.id === updated.id ? updated : e)) }))
        ),
        catchError(error =>
          isOfflineError(error) && this.offline.adopt(sessionId)
            ? this.offline.replaceExercise(sessionExerciseId, exerciseId)
            : throwError(() => error)
        )
      );
  }

  // ── Series ──────────────────────────────────────────────
  addSet(sessionId: number, sessionExerciseId: number, request: CreateWorkoutSetRequest): Observable<WorkoutSet> {
    if (this.offline.isLocal(sessionId)) return this.offline.addSet(sessionExerciseId, request);

    return this.http
      .post<WorkoutSet>(`${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}/sets`, request)
      .pipe(
        tap(set => this.offline.patchSnapshot(sessionId, s => ops.addSet(s, sessionExerciseId, set))),
        catchError(error =>
          isOfflineError(error) && this.offline.adopt(sessionId)
            ? this.offline.addSet(sessionExerciseId, request)
            : throwError(() => error)
        )
      );
  }

  deleteSet(sessionId: number, sessionExerciseId: number, setId: number): Observable<void> {
    if (this.offline.isLocal(sessionId)) return this.offline.deleteSet(sessionExerciseId, setId);

    return this.http.delete<void>(`${this.baseUrl}/${sessionId}/exercises/${sessionExerciseId}/sets/${setId}`).pipe(
      tap(() => this.offline.patchSnapshot(sessionId, s => ops.removeSet(s, sessionExerciseId, setId))),
      catchError(error =>
        isOfflineError(error) && this.offline.adopt(sessionId)
          ? this.offline.deleteSet(sessionExerciseId, setId)
          : throwError(() => error)
      )
    );
  }

  // ── Progreso ────────────────────────────────────────────
  getProgress(exerciseId: number): Observable<ExerciseProgressPoint[]> {
    return this.http.get<ExerciseProgressPoint[]>(`${this.baseUrl}/progress/${exerciseId}`);
  }
}