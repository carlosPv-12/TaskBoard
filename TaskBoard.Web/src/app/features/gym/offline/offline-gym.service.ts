import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Observable, Subject, firstValueFrom, of, throwError, timeout } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/auth/auth.service';
import { CACHE_PREFIX, isOfflineError, readJson, removeKey, writeJson } from '../../../core/offline/durable-json';
import { Exercise } from '../models/exercise.models';
import { Routine } from '../models/routine.models';
import {
  CreateWorkoutSetRequest,
  ExerciseStatus,
  FinishSessionRequest,
  SessionExercise,
  StartSessionRequest,
  WorkoutSession,
  WorkoutSet
} from '../models/workout-session.models';
import * as ops from './session-ops';

const PENDING_KEY = 'taskboard_offline_workout';
export const ROUTINES_KEY = `${CACHE_PREFIX}routines`;
export const CATALOG_KEY = `${CACHE_PREFIX}exercises`;
export const SESSIONS_KEY = `${CACHE_PREFIX}sessions`;
const ACTIVE_KEY = `${CACHE_PREFIX}active_session`;

/**
 * Un entreno guardado en el móvil que aún no está en el servidor. Si empezó sin conexión, `serverId` es
 * null y la sesión lleva un id negativo; si empezó con conexión y se cortó, `serverId` es el real.
 * Solo hay uno a la vez: es lo que cabe en una sesión de gimnasio sin cobertura.
 */
export interface PendingWorkout {
  clientId: string;
  /** De quién es: no se envía a otra cuenta. */
  email: string | null;
  serverId: number | null;
  session: WorkoutSession;
  /** Siguiente id provisional (negativo) para ejercicios y series. */
  nextTempId: number;
  /** El servidor rechazó el envío (no es un fallo de red): no se reintenta solo. */
  failed: string | null;
}

/** Texto del aviso fijo de «sin conexión», o null si no hace falta. */
export type OfflineNotice = { text: string; retry: boolean } | null;

/**
 * Modo sin conexión del gimnasio: lo que se hace sin cobertura se aplica a una copia local (durable,
 * en Preferences) y se envía entero al volver la conexión. El envío es idempotente: el servidor
 * identifica el entreno por `clientId`, así que reintentar no duplica nada.
 */
@Injectable({ providedIn: 'root' })
export class OfflineGymService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);

  readonly pending = signal<PendingWorkout | null>(readJson<PendingWorkout>(PENDING_KEY));
  /** Avisa de que un entreno terminado ya está en el servidor (ids provisional y real). */
  readonly synced$ = new Subject<{ localId: number; serverId: number }>();
  private flushing = false;

  /** El aviso fijo: entreno terminado esperando conexión, o con un problema que hay que reintentar. */
  readonly notice = computed<OfflineNotice>(() => {
    const pending = this.pending();
    if (pending?.session.status !== 'Finished') return null;
    return pending.failed
      ? { text: `No se pudo enviar el entreno: ${pending.failed}`, retry: true }
      : { text: 'Entreno guardado en el móvil. Se enviará solo al volver la conexión.', retry: false };
  });

  constructor() {
    const retry = () => void this.flush();
    window.addEventListener('online', retry);
    document.addEventListener('visibilitychange', () => document.visibilityState === 'visible' && retry());
    setInterval(retry, 30_000);
    effect(() => {
      if (this.auth.isAuthenticated()) retry();
    });
  }

  // ── Copias del servidor ─────────────────────────────────
  /** Recuerda el entreno en curso tal como está en el servidor (hace falta si se corta la conexión). */
  remember(session: WorkoutSession | null): void {
    if (session?.status === 'InProgress') writeJson(ACTIVE_KEY, session);
    else removeKey(ACTIVE_KEY);
  }

  snapshot(): WorkoutSession | null {
    return readJson<WorkoutSession>(ACTIVE_KEY);
  }

  /** Cambia la copia del entreno en curso si es la de ese id. */
  patchSnapshot(sessionId: number, change: (s: WorkoutSession) => WorkoutSession): void {
    const copy = this.snapshot();
    if (copy?.id === sessionId) this.remember(change(copy));
  }

  // ── Entreno local ───────────────────────────────────────
  /** ¿Este id es el del entreno guardado en el móvil? */
  isLocal(sessionId: number): boolean {
    return this.pending()?.session.id === sessionId;
  }

  /** Pasa a trabajar en el móvil con el entreno del servidor (se cortó la conexión). Falso si no hay copia fiable. */
  adopt(sessionId: number): boolean {
    if (this.isLocal(sessionId)) return true;
    const copy = this.snapshot();
    if (!copy || copy.id !== sessionId || this.pending()) return false;
    this.save({ clientId: crypto.randomUUID(), email: this.auth.email(), serverId: copy.id, session: copy, nextTempId: -1, failed: null });
    return true;
  }

  startLocal(request: StartSessionRequest, today: string): Observable<WorkoutSession> {
    if (this.pending()) {
      return throwError(() => this.refusal('Tienes un entreno sin enviar. Se enviará al volver la conexión.'));
    }
    const routines = readJson<Routine[]>(ROUTINES_KEY) ?? [];
    if (request.routineIds.some(id => !routines.some(r => r.id === id))) {
      return throwError(() => this.refusal('Sin conexión no se pueden cargar esas rutinas. Abre la pestaña Entreno con conexión una vez.'));
    }
    let next = -1;
    const nextId = () => next--;
    const session = ops.startLocal(
      request,
      routines,
      readJson<Exercise[]>(CATALOG_KEY) ?? [],
      nextId(),
      nextId,
      new Date(),
      today,
      this.lastBodyWeight()
    );
    const pending: PendingWorkout = {
      clientId: crypto.randomUUID(),
      email: this.auth.email(),
      serverId: null,
      session,
      nextTempId: next,
      failed: null
    };
    this.save(pending);
    return of(pending.session);
  }

  addSet(sessionExerciseId: number, request: CreateWorkoutSetRequest): Observable<WorkoutSet> {
    const pending = this.pending()!;
    const item = pending.session.exercises.find(e => e.id === sessionExerciseId);
    if (!item) return throwError(() => this.refusal('No se encontró el ejercicio.'));
    const set = ops.makeSet(item, request, pending.nextTempId--, pending.session.bodyWeightKg, new Date());
    this.save({ ...pending, session: this.touch(ops.addSet(pending.session, sessionExerciseId, set)) });
    return of(set);
  }

  deleteSet(sessionExerciseId: number, setId: number): Observable<void> {
    this.change(s => ops.removeSet(s, sessionExerciseId, setId));
    return of(undefined);
  }

  addExercise(exerciseId: number): Observable<SessionExercise> {
    const exercise = (readJson<Exercise[]>(CATALOG_KEY) ?? []).find(e => e.id === exerciseId);
    if (!exercise) return throwError(() => this.refusal('Sin conexión no se puede añadir ese ejercicio.'));
    const pending = this.pending()!;
    const result = ops.addExercise(pending.session, exercise, pending.nextTempId--);
    this.save({ ...pending, session: result.session });
    return of(result.added);
  }

  setExerciseStatus(sessionExerciseId: number, status: ExerciseStatus): Observable<SessionExercise> {
    this.change(s => ops.setExerciseStatus(s, sessionExerciseId, status, new Date()));
    return of(this.pending()!.session.exercises.find(e => e.id === sessionExerciseId)!);
  }

  replaceExercise(sessionExerciseId: number, exerciseId: number): Observable<SessionExercise> {
    const exercise = (readJson<Exercise[]>(CATALOG_KEY) ?? []).find(e => e.id === exerciseId);
    if (!exercise) return throwError(() => this.refusal('Sin conexión no se puede cambiar por ese ejercicio.'));
    const item = this.pending()!.session.exercises.find(e => e.id === sessionExerciseId);
    if (item && item.sets.length > 0) {
      return throwError(() => this.refusal('Este ejercicio ya tiene series. Quítalas antes de cambiarlo por otro.'));
    }
    this.change(s => ops.replaceExercise(s, sessionExerciseId, exercise));
    return of(this.pending()!.session.exercises.find(e => e.id === sessionExerciseId)!);
  }

  removeExercise(sessionExerciseId: number): Observable<void> {
    this.change(s => ops.removeExercise(s, sessionExerciseId));
    return of(undefined);
  }

  addRoutine(routineId: number): Observable<WorkoutSession> {
    const routine = (readJson<Routine[]>(ROUTINES_KEY) ?? []).find(r => r.id === routineId);
    if (!routine) return throwError(() => this.refusal('Sin conexión no se puede añadir esa rutina.'));
    const pending = this.pending()!;
    const session = ops.appendRoutine(pending.session, routine, readJson<Exercise[]>(CATALOG_KEY) ?? [], () => pending.nextTempId--);
    this.save({ ...pending, session });
    return of(session);
  }

  /** Termina el entreno en el móvil y lo envía si hay conexión. */
  finishLocal(request: FinishSessionRequest): void {
    this.change(s => ops.finishLocal(s, request, new Date()));
    void this.flush();
  }

  /** Descarta el entreno guardado en el móvil. */
  discard(): void {
    this.pending.set(null);
    removeKey(PENDING_KEY);
  }

  // ── Envío ───────────────────────────────────────────────
  /** Envía el entreno terminado que esté esperando. Nunca falla: si no puede, se queda para la próxima. */
  async flush(force = false): Promise<void> {
    const pending = this.pending();
    if (!pending || pending.session.status !== 'Finished' || this.flushing) return;
    if (pending.failed && !force) return;
    if (!this.auth.isAuthenticated() || (pending.email && pending.email !== this.auth.email())) return;

    this.flushing = true;
    try {
      const sent = await firstValueFrom(
        this.http
          .put<WorkoutSession>(`${environment.apiUrl}/WorkoutSessions/offline/${pending.clientId}`, ops.toBundle(pending.session, pending.serverId))
          .pipe(timeout(30_000))
      );
      this.discard();
      this.remember(null);
      this.synced$.next({ localId: pending.session.id, serverId: sent.id });
      this.snackBar
        .open('Entreno enviado', 'Ver resumen', { duration: 6000 })
        .onAction()
        .subscribe(() => void this.router.navigate(['/gym/sessions', sent.id, 'summary']));
    } catch (error) {
      // Sin red (o tardó demasiado): se reintentará. Si el servidor lo rechaza, se avisa y se espera al usuario.
      if (error instanceof HttpErrorResponse && error.status !== 0 && error.status !== 401) {
        this.save({ ...pending, failed: error.error?.error ?? 'el servidor lo rechazó' });
      }
    } finally {
      this.flushing = false;
    }
  }

  retry(): void {
    const pending = this.pending();
    if (pending) this.save({ ...pending, failed: null });
    void this.flush(true);
  }

  // ── Interno ─────────────────────────────────────────────
  private change(change: (s: WorkoutSession) => WorkoutSession): void {
    const pending = this.pending()!;
    this.save({ ...pending, session: this.touch(change(pending.session)) });
  }

  private touch(session: WorkoutSession): WorkoutSession {
    return { ...session, lastSetAt: ops.lastSetAt(session) };
  }

  private save(pending: PendingWorkout): void {
    this.pending.set(pending);
    writeJson(PENDING_KEY, pending);
  }

  /** Peso corporal para calcular la carga: el del último entreno que lo tuvo. */
  private lastBodyWeight(): number | null {
    const known = this.snapshot()?.bodyWeightKg;
    if (known != null) return known;
    return (readJson<WorkoutSession[]>(SESSIONS_KEY) ?? []).find(s => s.bodyWeightKg != null)?.bodyWeightKg ?? null;
  }

  /** Un error con el formato que ya muestran las pantallas (`error.error.error`). */
  private refusal(message: string): HttpErrorResponse {
    return new HttpErrorResponse({ status: 400, statusText: 'Sin conexión', error: { error: message } });
  }
}
