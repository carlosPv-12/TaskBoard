import { Injectable, computed, signal } from '@angular/core';
import { Capacitor } from '@capacitor/core';
import { Haptics, NotificationType } from '@capacitor/haptics';
import { LocalNotifications } from '@capacitor/local-notifications';

const NOTIFICATION_ID = 901; // el descanso usa 900; hábitos 100-199 y tareas 200-299
const CHANNEL = 'rest';
const STORAGE_KEY = 'taskboard_stopwatch';
const WARN_SECONDS = 3;

export interface RunningStopwatch {
  /** Id del ejercicio dentro del entreno (SessionExercise). */
  itemId: number;
  exerciseName: string;
  /** Hora de inicio (ms desde 1970). Se guarda la hora, no un contador: así sigue con la pantalla apagada. */
  startedAt: number;
  /** Segundos de la cuenta atrás, o null si cuenta hacia arriba. */
  countdown: number | null;
  /** Lado en los ejercicios unilaterales (1 o 2). */
  side: 1 | 2;
}

/**
 * Cronómetro de las series de tiempo (plancha, cinta, natación...). Solo hay uno en marcha a la vez.
 * El tiempo es siempre `ahora − hora de inicio`; el intervalo solo refresca la pantalla. Si Android pausa la app,
 * al volver la cuenta está al día y, en cuenta atrás, un aviso local salta al llegar a 0.
 */
@Injectable({ providedIn: 'root' })
export class StopwatchService {
  private readonly native = Capacitor.isNativePlatform();
  private readonly now = signal(Date.now());
  private timer: ReturnType<typeof setInterval> | null = null;
  private warned = false;
  private ended = false;
  private channelReady = false;

  readonly active = signal<RunningStopwatch | null>(null);

  readonly elapsedSeconds = computed(() => {
    const a = this.active();
    return a ? Math.max(0, Math.floor((this.now() - a.startedAt) / 1000)) : 0;
  });

  /** Segundos que faltan (cuenta atrás); null si cuenta hacia arriba o no hay cronómetro. */
  readonly remainingSeconds = computed(() => {
    const a = this.active();
    if (!a?.countdown) return null;
    return Math.max(0, Math.ceil(a.countdown - (this.now() - a.startedAt) / 1000));
  });

  /** "0:45" lo que se enseña en grande: lo que falta o lo que lleva. */
  readonly displayText = computed(() => {
    const total = this.remainingSeconds() ?? this.elapsedSeconds();
    return `${Math.floor(total / 60)}:${String(total % 60).padStart(2, '0')}`;
  });

  /** Los últimos 3 segundos de la cuenta atrás. */
  readonly warning = computed(() => {
    const r = this.remainingSeconds();
    return r !== null && r <= WARN_SECONDS;
  });

  constructor() {
    this.restore();
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible' && this.active()) this.now.set(Date.now());
    });
  }

  start(config: Omit<RunningStopwatch, 'startedAt'>): void {
    this.cancelNotification();
    const running: RunningStopwatch = { ...config, startedAt: Date.now() };
    this.active.set(running);
    this.warned = false;
    this.ended = false;
    this.now.set(Date.now());
    this.persist();
    this.tick();
    if (running.countdown) void this.scheduleEnd(running);
  }

  /** Para el cronómetro y devuelve los segundos medidos (mínimo 1). */
  stop(): number {
    const a = this.active();
    if (!a) return 0;
    const seconds = Math.max(1, Math.round((Date.now() - a.startedAt) / 1000));
    this.clear();
    return seconds;
  }

  /** Descarta el cronómetro sin guardar nada. */
  discard(): void {
    this.clear();
  }

  private clear(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = null;
    this.active.set(null);
    this.persist();
    this.cancelNotification();
  }

  private tick(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = setInterval(() => {
      this.now.set(Date.now());
      const r = this.remainingSeconds();
      if (r === null) return;
      if (r <= WARN_SECONDS && r > 0 && !this.warned) {
        this.warned = true;
        this.buzz('warn');
      }
      if (r === 0 && !this.ended) {
        this.ended = true;
        this.buzz('end');
      }
    }, 250);
  }

  private buzz(kind: 'warn' | 'end'): void {
    if (this.native) {
      if (kind === 'warn') void Haptics.vibrate({ duration: 150 }).catch(() => undefined);
      else void Haptics.notification({ type: NotificationType.Success }).catch(() => undefined);
    } else if ('vibrate' in navigator) {
      navigator.vibrate(kind === 'warn' ? 150 : [200, 100, 200]);
    }
  }

  private persist(): void {
    const a = this.active();
    if (a) localStorage.setItem(STORAGE_KEY, JSON.stringify(a));
    else localStorage.removeItem(STORAGE_KEY);
  }

  private restore(): void {
    try {
      const saved = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null') as RunningStopwatch | null;
      // Un cronómetro de hace más de 6 horas se dejó olvidado: se descarta
      if (!saved || Date.now() - saved.startedAt > 6 * 3_600_000) {
        localStorage.removeItem(STORAGE_KEY);
        return;
      }
      this.active.set(saved);
      this.now.set(Date.now());
      // Si la cuenta atrás ya terminó mientras la app no estaba, no se vuelve a vibrar
      this.warned = true;
      this.ended = true;
      this.tick();
    } catch {
      localStorage.removeItem(STORAGE_KEY);
    }
  }

  private cancelNotification(): void {
    if (this.native) void LocalNotifications.cancel({ notifications: [{ id: NOTIFICATION_ID }] }).catch(() => undefined);
  }

  /** Aviso del sistema al llegar a 0, por si la pantalla está apagada o la app en segundo plano. */
  private async scheduleEnd(a: RunningStopwatch): Promise<void> {
    if (!this.native || !a.countdown) return;
    try {
      if (!this.channelReady) {
        await LocalNotifications.createChannel({
          id: CHANNEL, name: 'Descanso entre series', description: 'Avisa cuando termina el descanso o el tiempo', importance: 4, vibration: true
        });
        this.channelReady = true;
      }
      const { display } = await LocalNotifications.checkPermissions();
      if (display !== 'granted') return;
      await LocalNotifications.schedule({
        notifications: [{
          id: NOTIFICATION_ID,
          title: 'Tiempo cumplido',
          body: a.exerciseName,
          channelId: CHANNEL,
          schedule: { at: new Date(a.startedAt + a.countdown * 1000), allowWhileIdle: true },
          extra: { route: '/gym/today' }
        }]
      });
    } catch {
      // Sin permiso o sin plugin: queda la cuenta en pantalla
    }
  }
}
