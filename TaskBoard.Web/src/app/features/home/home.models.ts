import { Day, DayBlock } from '../day/day.models';
import { Task } from '../tasks/task.models';
import { ActiveTimer } from '../time/time.service';

export type WidgetSize = 'S' | 'M' | 'L';
export type WidgetType = 'today' | 'timer' | 'gym' | 'habits' | 'tasks' | 'plan' | 'body' | 'brain' | 'ask';

export interface WidgetSettings {
  areaId?: number | null;
}

export interface DashboardWidget {
  id: string;
  type: WidgetType;
  size: WidgetSize;
  settings?: WidgetSettings | null;
}

export interface DashboardLayout {
  version: number;
  widgets: DashboardWidget[];
}

export interface WidgetMeta {
  type: WidgetType;
  name: string;
  icon: string;
  description: string;
  /** El primero es el de serie. Debe coincidir con DashboardService.Catalog. */
  sizes: WidgetSize[];
}

export const WIDGETS: readonly WidgetMeta[] = [
  { type: 'today', name: 'Hoy', icon: 'today', description: 'El horario del día', sizes: ['L', 'M'] },
  { type: 'timer', name: 'Cronómetro', icon: 'timer', description: 'Lo que está en marcha', sizes: ['M', 'S'] },
  { type: 'gym', name: 'Gimnasio', icon: 'fitness_center', description: 'Qué toca, racha y mejoras', sizes: ['M', 'S', 'L'] },
  { type: 'habits', name: 'Hábitos de hoy', icon: 'self_improvement', description: 'Marcar con un toque', sizes: ['M', 'S'] },
  { type: 'tasks', name: 'Tareas largas', icon: 'rocket_launch', description: 'Cursos y proyectos con su %', sizes: ['M', 'L'] },
  { type: 'plan', name: 'Plan 2027', icon: 'donut_large', description: 'Avance, horas y exámenes', sizes: ['M', 'L'] },
  { type: 'body', name: 'Cuerpo', icon: 'monitor_weight', description: 'Peso y evolución', sizes: ['S', 'M'] },
  { type: 'brain', name: 'Cerebro', icon: 'psychology', description: 'Preguntas y capturas', sizes: ['M'] },
  { type: 'ask', name: 'Preguntar a Claude', icon: 'forum', description: 'Abre la app de Claude', sizes: ['S'] }
];

export interface TodayData {
  day: Day;
  areas: { id: number; name: string; color: string }[];
}

export interface TimerData {
  active: ActiveTimer | null;
  next: DayBlock | null;
}

export interface GymData {
  routine: { id: number; name: string; color: string | null } | null;
  activeSessionId: number | null;
  streakWeeks: number;
  streakUnit: 'weeks' | 'days';
  weekSessions: number;
  weeklyTarget: number;
  records: { exerciseId: number; exerciseName: string; oneRepMaxKg: number; previousKg: number }[];
  improved: { exerciseId: number; name: string; percent: number }[];
}

export interface HabitToday {
  id: number;
  name: string;
  done: boolean;
  weekCount: number;
  target: number;
  streak: number;
  streakUnit: 'days' | 'weeks';
}

export type LongTasks = Task[];

export interface PlanData {
  percent: number;
  hours: number;
  hoursGoal: number;
  milestonesDone: number;
  milestonesTotal: number;
  areas: { name: string; color: string; minutes: number; goalMinutes: number }[];
  exams: { taskId: number; title: string; dueDate: string; daysLeft: number }[];
  dayNote: string | null;
  /** Semana de descarga de ahora o de los próximos 14 días (solo la cuenta que ve el cerebro). */
  deload: { start: string; end: string; active: boolean; daysUntil: number } | null;
}

export interface BodyData {
  weightKg: number | null;
  date: string | null;
  change30: number | null;
  points: { date: string; weightKg: number }[];
}
