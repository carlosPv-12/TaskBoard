import { ExerciseType } from './exercise.models';
import { RoutineTarget } from '../utils/target-text';

export interface RoutineExercise extends RoutineTarget {
  exerciseId: number;
  exerciseName: string;
  exerciseType: ExerciseType;
  order: number;
}

export interface Routine {
  id: number;
  name: string;
  createdAt: string;
  isArchived: boolean;
  /** 1 = lunes ... 7 = domingo. */
  dayOfWeek: number | null;
  description: string | null;
  color: string | null;
  exercises: RoutineExercise[];
}

export interface CreateRoutineRequest {
  name: string;
  exerciseIds: number[]; // el orden del array = orden en la rutina
  /** Un objetivo por ejercicio, en el mismo orden. */
  targets?: RoutineTarget[];
  dayOfWeek?: number | null;
  description?: string | null;
  color?: string | null;
}

/** Sustituye nombre y lista completa de ejercicios (los entrenos ya registrados no cambian). */
export type UpdateRoutineRequest = CreateRoutineRequest;
