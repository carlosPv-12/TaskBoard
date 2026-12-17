/** Fuerza = peso × repeticiones. Tiempo = duración (+ distancia y peso opcionales). */
export type ExerciseType = 'Strength' | 'Time';

/** Cómo se convierte lo que apuntas en carga efectiva (lo calcula el servidor). */
export type LoadMode = 'External' | 'PerHand' | 'Bodyweight' | 'RepsOnly';

export const LOAD_MODES: { value: LoadMode; label: string; icon: string }[] = [
  { value: 'External', label: 'Barra o máquina', icon: 'fitness_center' },
  { value: 'PerHand', label: 'Mancuernas', icon: 'exercise' },
  { value: 'Bodyweight', label: 'Peso corporal', icon: 'accessibility_new' },
  { value: 'RepsOnly', label: 'Solo repeticiones', icon: 'repeat' }
];

export interface Exercise {
  id: number;
  name: string;
  muscleGroup: string;
  type: ExerciseType;
  loadMode: LoadMode;
  bodyweightFactor: number | null;
  isUnilateral: boolean;
  secondaryMuscleGroups: string[];
}

/** Rutinas y última marca de un ejercicio. */
export interface ExerciseOverview {
  exerciseId: number;
  routines: string[];
  lastDate: string | null;
  lastWeight: number | null;
  lastReps: number | null;
  lastSeconds: number | null;
}

export interface CreateExerciseRequest {
  name: string;
  muscleGroup: string;
  type: ExerciseType;
  // Si no se envían, el servidor no los toca
  loadMode?: LoadMode;
  bodyweightFactor?: number | null;
  isUnilateral?: boolean;
  secondaryMuscleGroups?: string[];
}

/** Cambio propuesto por la clasificación automática. */
export interface ExerciseClassification {
  exerciseId: number;
  name: string;
  loadMode: LoadMode;
  bodyweightFactor: number | null;
  isUnilateral: boolean;
  secondaryMuscleGroups: string[];
}

export type UpdateExerciseRequest = CreateExerciseRequest;

export const EXERCISE_TYPE_LABELS: Record<ExerciseType, string> = {
  Strength: 'Fuerza',
  Time: 'Tiempo'
};

/** El backend acepta cualquier texto; en el front ofrecemos una lista cerrada para no tener "Pecho", "pecho" y "Pectoral". */
export const MUSCLE_GROUPS = [
  'Pecho',
  'Espalda',
  'Cuádriceps',
  'Isquios',
  'Glúteos',
  'Gemelos',
  'Hombros',
  'Bíceps',
  'Tríceps',
  'Core',
  'Cardio',
  'Cuerpo completo'
] as const;
