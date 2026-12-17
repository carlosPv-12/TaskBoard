import { HttpClient } from '@angular/common/http';
import { Injectable, NgZone, inject, signal } from '@angular/core';
import { App } from '@capacitor/app';
import { Capacitor } from '@capacitor/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface AppVersion {
  versionCode: number;
  versionName: string;
  url: string;
}

/** En la app de Android: ¿hay un APK más nuevo que este? En el navegador no hace nada. */
@Injectable({ providedIn: 'root' })
export class UpdateService {
  private readonly http = inject(HttpClient);
  private readonly zone = inject(NgZone);
  private dismissed = 0;

  readonly available = signal<AppVersion | null>(null);

  init(): void {
    if (!Capacitor.isNativePlatform()) return;
    void this.check();
    // La app puede pasar días abierta en segundo plano
    void App.addListener('appStateChange', ({ isActive }) => {
      if (isActive) this.zone.run(() => void this.check());
    });
  }

  /** Hasta la siguiente versión, o hasta que se vuelva a abrir la app. */
  dismiss(): void {
    this.dismissed = this.available()?.versionCode ?? 0;
    this.available.set(null);
  }

  /** La descarga la hace el navegador del móvil. */
  download(): void {
    const url = this.available()?.url;
    if (url?.startsWith('https://')) window.open(url, '_blank');
  }

  private async check(): Promise<void> {
    try {
      const [latest, info] = await Promise.all([
        firstValueFrom(this.http.get<AppVersion>(`${environment.apiUrl}/app/version`)),
        App.getInfo()
      ]);
      const newer = latest.versionCode > Number(info.build) && latest.versionCode !== this.dismissed;
      this.available.set(newer ? latest : null);
    } catch {
      // Sin conexión: ya se mirará la próxima vez
    }
  }
}
