import { CreateTaskRequest, Task } from './task.models';

/** Segundos del cronómetro en marcha, o 0. */
export function sessionSecondsOf(task: Task, now: number): number {
  if (task.activeStartedAt === null) return 0;
  return Math.max(0, Math.floor((now - Date.parse(task.activeStartedAt)) / 1000));
}

export function totalSecondsOf(task: Task, now: number): number {
  return task.trackedSeconds + sessionSecondsOf(task, now);
}

/** Todo lo que hay que mandar al editar el detalle sin perder campos. */
export function toRequest(task: Task): CreateTaskRequest {
  const { title, kind, areaId, description, url, status, startDate, dueDate, targetMinutes, progressMode, progressPercent } = task;
  return { title, kind, areaId, description, url, status, startDate, dueDate, targetMinutes, progressMode, progressPercent };
}

/** «faltan 72 días», «vence hoy», «atrasada 3 días». Las fechas son "yyyy-MM-dd". */
export function dueLabel(dueDate: string, today: string): string {
  const days = Math.round((Date.parse(dueDate) - Date.parse(today)) / 86_400_000);
  if (days === 0) return 'vence hoy';
  if (days === 1) return 'vence mañana';
  if (days > 1) return `faltan ${days} días`;
  return days === -1 ? 'atrasada 1 día' : `atrasada ${-days} días`;
}
