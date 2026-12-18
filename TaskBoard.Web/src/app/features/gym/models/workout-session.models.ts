import { ExerciseType, LoadMode } from './exercise.models';

/**
 * Una serie. Fuerza: weight + reps. Tiempo: durationSeconds (+ distanceKm y weight opcionales).
 * Los campos que no aplican llegan a null.
 */
export interface WorkoutSet {
  id: number;
  setNumber: number;
  weight: number | null; // decimal de C# → number (p. ej. 82.5)
  reps: number | null;
  durationSeconds: number | null;
  distanceKm: number | null;
  /** Kilos que cuentan de verdad; null si no hay carga medible. */
  effectiveLoadKg: number | null;
  volumeKg: number;
}

export type ExerciseStatus = 'Pending' | 'Done' | 'Skipped';

export interface SessionExercise {
  id: number;
  exerciseId: number;
  exerciseName: string;
  exerciseType: ExerciseType;
  order: number;
  loadMode: LoadMode;
  bodyweightFactor: number | null;
  isUnilateral: boolean;
  /** Objetivo copiado de la rutina. */
  targetSets: number | null;
  targetRepsMin: number | null;
  targetRepsMax: number | null;
  targetRir: number | null;
  /** Objetivo en segundos de los ejercicios de tiempo (plancha, cinta...). */
  targetSeconds: number | null;
  restSeconds: number | null;
  notes: string | null;
  supersetGroup: number | null;
  /** Doble progresión; solo llega mientras el ejercicio no tiene series. */
  suggestedWeight: number | null;
  suggestedReps: number | null;
  suggestionReason: string | null;
  /** Pendiente, terminado o saltado. «A medias» = pendiente con series. */
  status: ExerciseStatus;
  completedAt: string | null;
  /** Solo en el móvil: añadido sin conexión, el servidor no lo conoce todavía. */
  localOnly?: boolean;
  /** Solo en el móvil: el ejercicio que el servidor tenía en este hueco antes de «Cambiar por otro». */
  replacedFrom?: number | null;
  sets: WorkoutSet[];
}

export interface SessionRoutine {
  id: number;
  name: string;
}

export interface WorkoutSession {
  id: number;
  date: string; // DateOnly → "yyyy-MM-dd"
  routines: SessionRoutine[];
  routineId: number | null;
  /** Nombres unidos ("Pecho + Abdominales"); null en un entreno libre. */
  routineName: string | null;
  durationMinutes: number | null;
  status: 'InProgress' | 'Finished';
  /** ISO UTC; null en los entrenos registrados a posteriori desde el calendario. */
  startedAt: string | null;
  finishedAt: string | null;
  sessionRpe: number | null;
  notes: string | null;
  /** Hora de la última serie apuntada (solo en el detalle). */
  lastSetAt: string | null;
  /** Peso corporal usado para la carga; null si no hay mediciones. */
  bodyWeightKg: number | null;
  exercises: SessionExercise[]; // vacío en el GET de lista (calendario)
}

export interface CreateWorkoutSessionRequest {
  date: string;
  routineId?: number | null;
  durationMinutes?: number | null;
}

export interface UpdateWorkoutSessionRequest {
  durationMinutes: number | null;
}

export interface AddSessionExerciseRequest {
  exerciseId: number;
}

export interface CreateWorkoutSetRequest {
  weight?: number | null;
  reps?: number | null;
  durationSeconds?: number | null;
  distanceKm?: number | null;
}

export interface StartSessionRequest {
  routineIds: number[];
  date?: string;
}

export interface FinishSessionRequest {
  sessionRpe: number | null;
  notes: string | null;
  finishedAt?: string;
}

export type RecordKind = 'E1rm' | 'MaxLoad' | 'RepsAtLoad' | 'MaxReps';

export interface SummaryRecord {
  exerciseId: number;
  exerciseName: string;
  kind: RecordKind;
  value: number;
  previous: number;
  atLoadKg: number | null;
}

export interface SummaryComparison {
  exerciseId: number;
  exerciseName: string;
  unit: 'kg' | 'reps';
  current: number;
  previous: number;
  direction: 'up' | 'down' | 'same';
}

export interface ExerciseCounts {
  done: number;
  partial: number;
  skipped: number;
  untouched: number;
  partialNames: string[];
  skippedNames: string[];
}

export interface SessionSummary {
  sessionId: number;
  date: string;
  name: string;
  durationMinutes: number | null;
  sessionRpe: number | null;
  notes: string | null;
  setsDone: number;
  setsTarget: number | null;
  volumeKg: number;
  exercises: ExerciseCounts;
  totalReps: number;
  bodyWeightKg: number | null;
  records: SummaryRecord[];
  comparison: SummaryComparison[];
  comparedWith: string | null;
  muscles: { muscle: string; sets: number }[];
}
