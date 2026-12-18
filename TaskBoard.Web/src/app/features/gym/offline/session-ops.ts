import { Exercise, LoadMode } from '../models/exercise.models';
import { Routine } from '../models/routine.models';
import {
  CreateWorkoutSetRequest,
  FinishSessionRequest,
  ExerciseStatus,
  SessionExercise,
  StartSessionRequest,
  WorkoutSession,
  WorkoutSet
} from '../models/workout-session.models';

/**
 * Operaciones sobre un entreno guardado en el móvil. Son funciones puras (no tocan red ni disco) y
 * devuelven un entreno nuevo. Replican lo mínimo que hace el servidor para que la pantalla se vea igual;
 * al enviarlo, el servidor recalcula todo y su resultado es el que vale.
 */

/** Carga efectiva de una serie (misma regla que LoadCalculator del servidor). */
export function effectiveLoad(
  mode: LoadMode,
  isUnilateral: boolean,
  factor: number | null,
  weight: number | null,
  bodyWeightKg: number | null
): number | null {
  let load: number | null;
  switch (mode) {
    case 'External':
      load = weight ?? 0;
      break;
    case 'PerHand':
      load = (weight ?? 0) * (isUnilateral ? 1 : 2);
      break;
    case 'Bodyweight':
      load = bodyWeightKg === null ? null : bodyWeightKg * (factor ?? 1) + (weight ?? 0);
      break;
    default:
      load = null;
  }
  return load === null ? null : Math.max(0, Math.round(load * 100) / 100);
}

/** Una serie nueva con la carga y el volumen calculados. */
export function makeSet(
  item: SessionExercise,
  request: CreateWorkoutSetRequest,
  id: number,
  bodyWeightKg: number | null,
  now: Date
): WorkoutSet & { createdAt: string } {
  const strength = item.exerciseType === 'Strength';
  const weight =
    item.exerciseType === 'Time' ? (request.weight ?? null) : item.loadMode === 'RepsOnly' ? null : (request.weight ?? 0);
  const load = strength ? effectiveLoad(item.loadMode, item.isUnilateral, item.bodyweightFactor, weight, bodyWeightKg) : null;
  return {
    id,
    setNumber: item.sets.length === 0 ? 1 : Math.max(...item.sets.map(s => s.setNumber)) + 1,
    weight,
    reps: request.reps ?? null,
    durationSeconds: request.durationSeconds ?? null,
    distanceKm: request.distanceKm ?? null,
    effectiveLoadKg: load,
    volumeKg: strength ? (load ?? 0) * (request.reps ?? 0) * (item.isUnilateral ? 2 : 1) : 0,
    createdAt: now.toISOString()
  };
}

export function addSet(session: WorkoutSession, sessionExerciseId: number, set: WorkoutSet): WorkoutSession {
  return mapExercise(session, sessionExerciseId, e => ({ ...e, sets: [...e.sets, set] }));
}

/** Quita la serie y renumera las demás, como hace el servidor. */
export function removeSet(session: WorkoutSession, sessionExerciseId: number, setId: number): WorkoutSession {
  return mapExercise(session, sessionExerciseId, e => ({
    ...e,
    sets: e.sets.filter(s => s.id !== setId).map((s, i) => ({ ...s, setNumber: i + 1 }))
  }));
}

/** «Cambiar por otro»: el nuevo ocupa el hueco (orden, descanso, notas); el objetivo solo si es del mismo tipo. */
export function replaceExercise(session: WorkoutSession, id: number, exercise: Exercise): WorkoutSession {
  return mapExercise(session, id, e => {
    const sameType = e.exerciseType === exercise.type;
    const origin = e.localOnly ? undefined : (e.replacedFrom ?? e.exerciseId);
    return {
      ...e,
      exerciseId: exercise.id,
      exerciseName: exercise.name,
      exerciseType: exercise.type,
      loadMode: exercise.loadMode,
      bodyweightFactor: exercise.bodyweightFactor,
      isUnilateral: exercise.isUnilateral,
      targetSets: sameType ? e.targetSets : null,
      targetRepsMin: sameType ? e.targetRepsMin : null,
      targetRepsMax: sameType ? e.targetRepsMax : null,
      targetRir: sameType ? e.targetRir : null,
      targetSeconds: sameType ? e.targetSeconds : null,
      suggestedWeight: null,
      suggestedReps: null,
      suggestionReason: null,
      replacedFrom: origin === exercise.id ? undefined : origin
    };
  });
}

/** Terminar, saltar o reabrir un ejercicio. Repetirlo no cambia la hora. */
export function setExerciseStatus(session: WorkoutSession, id: number, status: ExerciseStatus, now: Date): WorkoutSession {
  return mapExercise(session, id, e => {
    if (e.status === status && (status === 'Pending' || e.completedAt)) return e;
    return { ...e, status, completedAt: status === 'Pending' ? null : now.toISOString() };
  });
}

export function removeExercise(session: WorkoutSession, sessionExerciseId: number): WorkoutSession {
  return { ...session, exercises: session.exercises.filter(e => e.id !== sessionExerciseId) };
}

/** Un ejercicio suelto al final, sin objetivo. */
export function addExercise(session: WorkoutSession, exercise: Exercise, id: number): { session: WorkoutSession; added: SessionExercise } {
  const added: SessionExercise = {
    ...blankExercise(exercise, id),
    localOnly: true,
    order: session.exercises.length === 0 ? 0 : Math.max(...session.exercises.map(e => e.order)) + 1
  };
  return { session: { ...session, exercises: [...session.exercises, added] }, added };
}

/** Los ejercicios de una rutina al final del entreno, con su objetivo (lo que hace el servidor al empezar). */
export function appendRoutine(
  session: WorkoutSession,
  routine: Routine,
  catalog: Exercise[],
  nextId: () => number
): WorkoutSession {
  const byId = new Map(catalog.map(e => [e.id, e]));
  let order = session.exercises.length === 0 ? 0 : Math.max(...session.exercises.map(e => e.order)) + 1;
  const added = [...routine.exercises]
    .sort((a, b) => a.order - b.order)
    .map(re => {
      const exercise = byId.get(re.exerciseId);
      return {
        ...blankExercise(
          exercise ?? {
            id: re.exerciseId,
            name: re.exerciseName,
            muscleGroup: '',
            type: re.exerciseType,
            loadMode: 'External',
            bodyweightFactor: null,
            isUnilateral: false,
            secondaryMuscleGroups: []
          },
          nextId()
        ),
        order: order++,
        targetSets: re.targetSets,
        targetRepsMin: re.targetRepsMin,
        targetRepsMax: re.targetRepsMax,
        targetRir: re.targetRir,
        targetSeconds: re.targetSeconds,
        restSeconds: re.restSeconds,
        notes: re.notes,
        supersetGroup: re.supersetGroup
      } satisfies SessionExercise;
    });

  return {
    ...session,
    routines: [...session.routines, { id: routine.id, name: routine.name }],
    routineId: session.routineId ?? routine.id,
    routineName: [...session.routines.map(r => r.name), routine.name].join(' + '),
    exercises: [...session.exercises, ...added]
  };
}

/** El entreno que se crea al pulsar «Empezar» sin conexión. */
export function startLocal(
  request: StartSessionRequest,
  routines: Routine[],
  catalog: Exercise[],
  id: number,
  nextId: () => number,
  now: Date,
  today: string,
  bodyWeightKg: number | null
): WorkoutSession {
  let session: WorkoutSession = {
    id,
    date: request.date ?? today,
    routines: [],
    routineId: null,
    routineName: null,
    durationMinutes: null,
    status: 'InProgress',
    startedAt: now.toISOString(),
    finishedAt: null,
    sessionRpe: null,
    notes: null,
    lastSetAt: null,
    bodyWeightKg,
    exercises: []
  };
  for (const routineId of [...new Set(request.routineIds)]) {
    const routine = routines.find(r => r.id === routineId);
    if (routine) session = appendRoutine(session, routine, catalog, nextId);
  }
  return session;
}

/** Cierra el entreno en el móvil: duración y hora de fin, como el servidor. */
export function finishLocal(session: WorkoutSession, request: FinishSessionRequest, now: Date): WorkoutSession {
  const finishedAt = request.finishedAt ? new Date(request.finishedAt) : now;
  const started = session.startedAt ? new Date(session.startedAt) : finishedAt;
  const minutes = Math.round((finishedAt.getTime() - started.getTime()) / 60_000);
  return {
    ...session,
    status: 'Finished',
    finishedAt: finishedAt.toISOString(),
    sessionRpe: request.sessionRpe,
    notes: request.notes?.trim() || null,
    durationMinutes: Math.min(600, Math.max(1, minutes))
  };
}

/** La hora de la última serie apuntada. */
export function lastSetAt(session: WorkoutSession): string | null {
  const times = session.exercises.flatMap(e => e.sets).map(s => (s as { createdAt?: string }).createdAt ?? '');
  return times.filter(Boolean).sort().at(-1) ?? null;
}

/** Lo que se envía al servidor (PUT /WorkoutSessions/offline/{clientId}). */
export function toBundle(session: WorkoutSession, serverId: number | null) {
  return {
    sessionId: serverId,
    date: session.date,
    routineIds: session.routines.map(r => r.id),
    startedAt: session.startedAt,
    finishedAt: session.status === 'Finished' ? session.finishedAt : null,
    sessionRpe: session.sessionRpe,
    notes: session.notes,
    exercises: session.exercises.map(e => ({
      exerciseId: e.exerciseId,
      replacesExerciseId: e.replacedFrom ?? null,
      status: e.status,
      completedAt: e.completedAt,
      sets: e.sets.map(s => ({
        weight: s.weight,
        reps: s.reps,
        durationSeconds: s.durationSeconds,
        distanceKm: s.distanceKm,
        createdAt: (s as { createdAt?: string }).createdAt ?? null
      }))
    }))
  };
}

function blankExercise(exercise: Exercise, id: number): SessionExercise {
  return {
    id,
    exerciseId: exercise.id,
    exerciseName: exercise.name,
    exerciseType: exercise.type,
    order: 0,
    loadMode: exercise.loadMode,
    bodyweightFactor: exercise.bodyweightFactor,
    isUnilateral: exercise.isUnilateral,
    targetSets: null,
    targetRepsMin: null,
    targetRepsMax: null,
    targetRir: null,
    targetSeconds: null,
    restSeconds: null,
    notes: null,
    supersetGroup: null,
    suggestedWeight: null,
    suggestedReps: null,
    suggestionReason: null,
    status: 'Pending',
    completedAt: null,
    sets: []
  };
}

function mapExercise(session: WorkoutSession, id: number, change: (e: SessionExercise) => SessionExercise): WorkoutSession {
  return { ...session, exercises: session.exercises.map(e => (e.id === id ? change(e) : e)) };
}
