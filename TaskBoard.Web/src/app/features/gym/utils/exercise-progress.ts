import { SessionExercise, WorkoutSession } from '../models/workout-session.models';

/** Cómo va un ejercicio: «partial» = empezado (tiene series) pero sin terminar. */
export type ExerciseState = 'done' | 'skipped' | 'partial' | 'pending';

export function exerciseState(item: SessionExercise): ExerciseState {
  if (item.status === 'Done') return 'done';
  if (item.status === 'Skipped') return 'skipped';
  return item.sets.length > 0 ? 'partial' : 'pending';
}

/** Terminado o saltado: ya no hay nada que hacer en él. */
export function isClosed(item: SessionExercise): boolean {
  return item.status !== 'Pending';
}

export interface SessionProgress {
  total: number;
  closed: number;
  /** Ejercicios sin terminar ni saltar (también los empezados). */
  open: number;
  /** El primer ejercicio sin cerrar, o null si todos están cerrados. */
  currentId: number | null;
  /** Posición (1-based) del ejercicio actual. */
  position: number;
  /** Los que quedan después del actual. */
  remaining: number;
  percent: number;
  text: string;
}

/** «Ejercicio 3 de 8 · quedan 5» y lo que hace falta para la barra. */
export function sessionProgress(session: WorkoutSession | null): SessionProgress | null {
  const items = [...(session?.exercises ?? [])].sort((a, b) => a.order - b.order);
  if (items.length === 0) return null;

  const closed = items.filter(isClosed).length;
  const index = items.findIndex(e => !isClosed(e));
  const open = items.length - closed;
  const position = index < 0 ? items.length : index + 1;
  const remaining = Math.max(0, open - 1);

  return {
    total: items.length,
    closed,
    open,
    currentId: index < 0 ? null : items[index].id,
    position,
    remaining,
    percent: Math.round((closed / items.length) * 100),
    text:
      open === 0
        ? 'Todos los ejercicios terminados'
        : `Ejercicio ${position} de ${items.length} · ${remaining === 0 ? 'es el último' : remaining === 1 ? 'queda 1' : `quedan ${remaining}`}`
  };
}

/** ¿Ya hizo las series que pide la rutina? Solo si el ejercicio tiene objetivo y sigue pendiente. */
export function reachedTarget(item: SessionExercise): boolean {
  return item.status === 'Pending' && !!item.targetSets && item.sets.length >= item.targetSets;
}

/** «3 × 8 · 90 kg» o «3 × 45 s»: lo que se ve en la tarjeta plegada. */
export function doneSummary(item: SessionExercise): string {
  const sets = item.sets;
  if (sets.length === 0) return 'sin series';
  const number = (n: number) => String(Math.round(n * 100) / 100).replace('.', ',');

  if (item.exerciseType === 'Time') {
    const seconds = sets.map(s => s.durationSeconds ?? 0);
    const total = seconds.reduce((a, b) => a + b, 0);
    const text = (s: number) => (s >= 60 ? `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')} min` : `${s} s`);
    return sets.length === 1 ? text(total) : seconds.every(s => s === seconds[0]) ? `${sets.length} × ${text(seconds[0])}` : `${sets.length} series · ${text(total)}`;
  }

  const reps = sets.map(s => s.reps ?? 0);
  const repsText = reps.every(r => r === reps[0]) ? String(reps[0]) : `${Math.min(...reps)}-${Math.max(...reps)}`;
  const loads = sets.map(s => s.weight ?? 0);
  const top = Math.max(...loads);
  const load = item.loadMode === 'RepsOnly' || (top === 0 && item.loadMode !== 'PerHand') ? '' : ` · ${number(top)} kg${loads.some(l => l !== top) ? ' (máx.)' : ''}`;
  return `${sets.length} × ${repsText}${load}`;
}
