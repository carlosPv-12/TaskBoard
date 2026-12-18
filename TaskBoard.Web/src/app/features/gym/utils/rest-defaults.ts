import { normalizeText } from '../../../shared/utils/normalize-text';

export const DEFAULT_REST = { basic: 120, other: 75 };

export interface RestSettings {
  basic: number;
  other: number;
}

/** Básicos: sentadilla, peso muerto, press, remo y dominadas (las aperturas y los press de aislamiento no). */
const COMPOUND = /sentadilla|peso muerto|\bpress\b|\bremo\b|dominada|squat|deadlift|pull.?up|chin.?up|hip thrust/;
const ISOLATION = /frances|aperturas?|extension|curl|elevacion(es)? (lateral|frontal)|face pull/;

export function isCompound(name: string): boolean {
  const text = normalizeText(name);
  return COMPOUND.test(text) && !ISOLATION.test(text);
}

/** El descanso de un ejercicio: el de su objetivo (0 = sin descanso) o, si no tiene, el de Ajustes según sea básico o no. */
export function restFor(item: { restSeconds: number | null; exerciseName: string }, settings: RestSettings): number {
  if (item.restSeconds !== null && item.restSeconds !== undefined) return item.restSeconds;
  return isCompound(item.exerciseName) ? settings.basic : settings.other;
}
