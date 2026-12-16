import { Injectable, NgZone, computed, inject, signal } from '@angular/core';
import { Capacitor } from '@capacitor/core';
import { Haptics, NotificationType } from '@capacitor/haptics';
import { LocalNotifications } from '@capacitor/local-notifications';

const REST_NOTIFICATION_ID = 900; // fuera de los rangos de hábitos (100-199) y tareas (200-299)
const REST_CHANNEL = 'rest';
const STORAGE_KEY = 'taskboard_rest_timer';

/** Cuenta atrás entre series. Al acabar vibra; en segundo plano avisa con una notificación local. */
@Injectable({ providedIn: 'root' })
export class RestTimerService {
  private readonly zone = inject(NgZone);
  private readonly native = Capacitor.isNativePlatform();

  private readonly endsAt = signal<number | null>(null);
  private readonly now = signal(Date.now());
  private timer: ReturnType<typeof setInterval> | null = null;
  private channelReady = false;

  /** Ejercicio al que corresponde el descanso (para mostrarlo). */
  readonly label = signal('');
  readonly total = signal(0);

  readonly remaining = computed(() => {
    const end = this.endsAt();
    return end === null ? 0 : Math.max(0, Math.ceil((end - this.now()) / 1000));
  });
  readonly running = computed(() => this.endsAt() !== null);

  /** "2:41" */
  readonly text = computed(() => {
    const r = this.remaining();
    return `${Math.floor(r / 60)}:${String(r % 60).padStart(2, '0')}`;
  });

  /** Duraciones rápidas del descanso manual (segundos). */
  readonly presets = [60, 90, 120, 180];

  constructor() {
    this.restore();

    // Al volver a la app (pantalla apagada, otra app) la cuenta se pone al día: se calcula con la hora de fin,
    // no con el intervalo, que el sistema pausa en segundo plano.
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState !== 'visible' || this.endsAt() === null) return;
      this.now.set(Date.now());
      if (this.remaining() === 0) this.finish();
    });
  }

  /** La hora de fin se guarda: así el descanso sobrevive a recargas y a que Android descargue la app. */
  private persist(): void {
    const end = this.endsAt();
    if (end === null) localStorage.removeItem(STORAGE_KEY);
    else localStorage.setItem(STORAGE_KEY, JSON.stringify({ end, label: this.label(), total: this.total() }));
  }

  private restore(): void {
    try {
      const saved = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null') as { end: number; label: string; total: number } | null;
      if (!saved || saved.end <= Date.now()) {
        localStorage.removeItem(STORAGE_KEY);
        return;
      }
      this.label.set(saved.label);
      this.total.set(saved.total);
      this.endsAt.set(saved.end);
      this.now.set(Date.now());
      this.tick();
    } catch {
      localStorage.removeItem(STORAGE_KEY);
    }
  }

  private tick(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = setInterval(() => {
      this.now.set(Date.now());
      if (this.remaining() === 0) this.finish();
    }, 250);
  }

  /** Suma o resta segundos al descanso en marcha (mínimo: termina al instante). */
  adjust(delta: number): void {
    const end = this.endsAt();
    if (end === null) return;
    const next = end + delta * 1000;
    if (next <= Date.now()) {
      this.finish();
      return;
    }
    this.endsAt.set(next);
    this.total.set(Math.max(1, this.total() + delta));
    this.now.set(Date.now());
    this.persist();
    void this.scheduleNotification(Math.ceil((next - Date.now()) / 1000), this.label());
  }

  /** Descanso manual, sin haber marcado una serie. */
  startManual(seconds: number): void {
    this.start(seconds, 'Descanso');
  }

  start(seconds: number, label: string): void {
    this.stop();
    this.label.set(label);
    this.total.set(seconds);
    this.endsAt.set(Date.now() + seconds * 1000);
    this.now.set(Date.now());

    this.tick();
    this.persist();

    void this.scheduleNotification(seconds, label);
  }

  /** Sin vibrar ni avisar. */
  stop(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = null;
    this.endsAt.set(null);
    this.persist();
    if (this.native) void LocalNotifications.cancel({ notifications: [{ id: REST_NOTIFICATION_ID }] }).catch(() => undefined);
  }

  private finish(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = null;
    this.endsAt.set(null);
    this.persist();

    if (this.native) {
      // Ya estamos en primer plano: la notificación programada sobra
      void LocalNotifications.cancel({ notifications: [{ id: REST_NOTIFICATION_ID }] }).catch(() => undefined);
      void Haptics.notification({ type: NotificationType.Success }).catch(() => undefined);
    } else if ('vibrate' in navigator) {
      navigator.vibrate([200, 100, 200]);
    }
  }

  private async scheduleNotification(seconds: number, label: string): Promise<void> {
    if (!this.native) return;

    try {
      if (!this.channelReady) {
        await LocalNotifications.createChannel({
          id: REST_CHANNEL,
          name: 'Descanso entre series',
          description: 'Avisa cuando termina el descanso',
          importance: 4,
          vibration: true
        });
        this.channelReady = true;
      }

      const { display } = await LocalNotifications.checkPermissions();
      if (display !== 'granted') return;

      await LocalNotifications.schedule({
        notifications: [
          {
            id: REST_NOTIFICATION_ID,
            title: 'Descanso terminado',
            body: label ? `Siguiente serie de ${label}` : 'Siguiente serie',
            channelId: REST_CHANNEL,
            schedule: { at: new Date(Date.now() + seconds * 1000), allowWhileIdle: true },
            extra: { route: '/gym/today' }
          }
        ]
      });
    } catch {
      // Sin permiso o sin plugin: queda la cuenta atrás en pantalla
    }
  }
}
