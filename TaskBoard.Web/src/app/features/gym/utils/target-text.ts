export interface RoutineTarget {
  targetSets: number | null;
  targetRepsMin: number | null;
  targetRepsMax: number | null;
  targetRir: number | null;
  /** Ejercicios de tiempo: duración objetivo de cada serie. */
  targetSeconds: number | null;
  restSeconds: number | null;
  notes: string | null;
  supersetGroup: number | null;
}

export const EMPTY_TARGET: RoutineTarget = {
  targetSets: null,
  targetRepsMin: null,
  targetRepsMax: null,
  targetRir: null,
  targetSeconds: null,
  restSeconds: null,
  notes: null,
  supersetGroup: null
};

/** "4 × 4-6 · RIR 2 · 3 min"; cadena vacía si no hay objetivo. */
export function targetText(t: Partial<RoutineTarget>): string {
  const parts: string[] = [];

  const reps =
    t.targetRepsMin && t.targetRepsMax && t.targetRepsMin !== t.targetRepsMax
      ? `${t.targetRepsMin}-${t.targetRepsMax}`
      : String(t.targetRepsMax ?? t.targetRepsMin ?? '');

  if (t.targetSeconds) {
    const time = t.targetSeconds >= 60 && t.targetSeconds % 60 === 0 ? `${t.targetSeconds / 60} min` : `${t.targetSeconds} s`;
    parts.push(t.targetSets ? `${t.targetSets} × ${time}` : time);
  } else if (t.targetSets && reps) parts.push(`${t.targetSets} × ${reps}`);
  else if (t.targetSets) parts.push(`${t.targetSets} series`);
  else if (reps) parts.push(`${reps} reps`);

  if (t.targetRir !== null && t.targetRir !== undefined) parts.push(`RIR ${t.targetRir}`);

  if (t.restSeconds) {
    const minutes = t.restSeconds / 60;
    parts.push(Number.isInteger(minutes) ? `${minutes} min` : `${t.restSeconds} s`);
  }

  return parts.join(' · ');
}

export const WEEKDAY_NAMES = ['', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado', 'Domingo'];

export const ROUTINE_COLORS = [
  { value: '#0a84ff', label: 'Azul' },
  { value: '#30d158', label: 'Verde' },
  { value: '#ff9f0a', label: 'Naranja' },
  { value: '#ff453a', label: 'Rojo' },
  { value: '#bf5af2', label: 'Morado' },
  { value: '#8e8e93', label: 'Gris' }
];

/** Lunes = 1 ... domingo = 7 (getDay() da 0 para el domingo). */
export function isoWeekday(date: Date): number {
  return date.getDay() === 0 ? 7 : date.getDay();
}
