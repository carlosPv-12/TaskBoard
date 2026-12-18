import { BodySummary } from '../../settings/body/body.models';

export interface WeekStat {
  weekStart: string;
  sessions: number;
  volumeKg: number;
}

export interface OverviewStats {
  weeklyTarget: number;
  weeks: WeekStat[];
  /** El número de la racha, en weeks o days según streakUnit. */
  streakWeeks: number;
  streakUnit: 'weeks' | 'days';
  averageDurationMinutes: number | null;
  heatmap: { date: string; sessions: number }[];
  recentRecords: { exerciseId: number; exerciseName: string; oneRepMaxKg: number; previousKg: number; date: string }[];
}

export interface ExerciseStats {
  exerciseId: number;
  name: string;
  type: 'Strength' | 'Time';
  loadMode: 'External' | 'PerHand' | 'Bodyweight' | 'RepsOnly';
  needsBodyWeight: boolean;
  repsMode: boolean;
  points: {
    date: string;
    oneRepMaxKg: number | null;
    bestLoadKg: number | null;
    totalReps: number;
    maxReps: number;
    volumeKg: number;
  }[];
  records: { reps: number; loadKg: number; date: string }[];
  history: { sessionId: number; date: string; sets: { weight: number | null; loadKg: number | null; reps: number | null }[] }[];
  suggestedWeight: number | null;
  suggestedReps: number | null;
  suggestionReason: string | null;
}

export interface MuscleStats {
  bandMin: number;
  bandMax: number;
  weeks: string[];
  muscles: { muscle: string; sets: number[]; thisWeekSets: number; lastWeekSets: number; status: 'low' | 'ok' | 'high' }[];
  split: { name: string; sets: number; percent: number }[];
}

export interface BodyStats {
  summary: BodySummary;
  lifts: {
    lift: string;
    exerciseId: number | null;
    exerciseName: string | null;
    oneRepMaxKg: number | null;
    bodyWeightKg: number | null;
    ratio: number | null;
    level: string | null;
    nextLevelRatio: number | null;
    nextLevel: string | null;
  }[];
}
