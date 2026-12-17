export type BlockKind = 'Study' | 'Gym' | 'Habit' | 'Break' | 'Other';
export type BlockStatus = 'Pending' | 'InProgress' | 'Done' | 'Skipped';

export const BLOCK_KINDS: readonly { value: BlockKind; label: string; icon: string }[] = [
  { value: 'Study', label: 'Estudio', icon: 'menu_book' },
  { value: 'Gym', label: 'Gimnasio', icon: 'fitness_center' },
  { value: 'Habit', label: 'Hábito', icon: 'self_improvement' },
  { value: 'Break', label: 'Descanso', icon: 'local_cafe' },
  { value: 'Other', label: 'Otro', icon: 'event' }
];

export interface DayBlock {
  id: number;
  start: string; // "HH:mm:ss", hora de Madrid
  end: string;
  title: string;
  kind: BlockKind;
  areaId: number | null;
  taskItemId: number | null;
  routineId: number | null;
  habitId: number | null;
  plannedMinutes: number;
  status: BlockStatus;
  details: string | null;
  /** Tiempo cerrado apuntado en el bloque. */
  trackedSeconds: number;
  activeStartedAt: string | null;
}

export interface Day {
  date: string;
  exists: boolean;
  note: string | null;
  createdBy: 'App' | 'Claude';
  blocks: DayBlock[];
}

export type SaveBlockRequest = Omit<DayBlock, 'id' | 'plannedMinutes' | 'status' | 'trackedSeconds' | 'activeStartedAt'>;
