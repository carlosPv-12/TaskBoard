export interface Task {
  id: number;
  title: string;
  isDone: boolean;
  createdAt: string;
  kind: TaskKind;
  areaId: number | null;
  parentId: number | null;
  description: string | null;
  url: string | null;
  status: TaskState;
  startDate: string | null;
  dueDate: string | null;
  targetMinutes: number | null;
  progressMode: ProgressMode;
  progressPercent: number | null;
  /** % calculado por el servidor. */
  percent: number;
  /** Tiempo cerrado (incluye subtareas); el cronómetro en marcha va aparte. */
  trackedSeconds: number;
  activeEntryId: number | null;
  activeStartedAt: string | null;
  subtasks: Task[];
}

export type TaskKind = 'Simple' | 'Course' | 'Project' | 'Goal';
export type TaskState = 'Pending' | 'InProgress' | 'Paused' | 'Done';
export type ProgressMode = 'Manual' | 'Subtasks' | 'Time';

export const TASK_KINDS: readonly { value: TaskKind; label: string; hint: string; icon: string }[] = [
  { value: 'Simple', label: 'Sencilla', hint: 'Algo que se hace y ya está', icon: 'check_circle' },
  { value: 'Course', label: 'Curso', hint: 'Un curso o una ruta, por módulos', icon: 'school' },
  { value: 'Project', label: 'Proyecto', hint: 'Varios pasos hasta terminarlo', icon: 'rocket_launch' },
  { value: 'Goal', label: 'Meta', hint: 'Un examen u objetivo con fecha', icon: 'flag' }
];

export const TASK_STATES: readonly { value: TaskState; label: string }[] = [
  { value: 'Pending', label: 'Pendiente' },
  { value: 'InProgress', label: 'En curso' },
  { value: 'Paused', label: 'En pausa' },
  { value: 'Done', label: 'Hecha' }
];

export const PROGRESS_MODES: readonly { value: ProgressMode; label: string }[] = [
  { value: 'Manual', label: 'Lo pongo yo' },
  { value: 'Subtasks', label: 'Subtareas hechas' },
  { value: 'Time', label: 'Horas dedicadas' }
];

export interface Area {
  id: number;
  name: string;
  color: string;
  icon: string;
  weeklyGoalMinutes: number;
}

export interface TimeEntry {
  id: number;
  startedAt: string;
  stoppedAt: string | null;
  durationSeconds: number | null;
  note?: string | null;
  source?: 'App' | 'Claude' | 'Manual';
}

/** Sirve para crear y para editar el detalle: lo que no venga queda vacío. */
export interface CreateTaskRequest {
  title: string;
  kind?: TaskKind;
  areaId?: number | null;
  parentId?: number | null;
  description?: string | null;
  url?: string | null;
  status?: TaskState;
  startDate?: string | null;
  dueDate?: string | null;
  targetMinutes?: number | null;
  progressMode?: ProgressMode;
  progressPercent?: number | null;
}

export interface UpdateTaskRequest {
  title: string;
  isDone: boolean;
}

export type StatsPeriod = 'week' | 'month';

export interface DailyTime {
  date: string; // "yyyy-MM-dd", día LOCAL
  seconds: number;
}

export interface TaskTimeStats {
  period: StatsPeriod;
  from: string;
  to: string;
  totalSeconds: number;
  previousTotalSeconds: number;
  activeDays: number;
  days: DailyTime[];
}