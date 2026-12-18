import { Injectable } from '@angular/core';
import { Capacitor, registerPlugin } from '@capacitor/core';

interface DictationPlugin {
  start(options: { language: string; prompt: string }): Promise<{ text: string }>;
}

/** Lo mínimo de la API de voz del navegador que se usa (no está en los tipos de TypeScript). */
interface BrowserRecognition {
  lang: string;
  interimResults: boolean;
  maxAlternatives: number;
  onresult: ((event: { results: ArrayLike<ArrayLike<{ transcript: string }>> }) => void) | null;
  onerror: ((event: { error: string }) => void) | null;
  onend: (() => void) | null;
  start(): void;
  stop(): void;
}

const LANGUAGE = 'es-ES';
const nativePlugin = Capacitor.isNativePlatform() ? registerPlugin<DictationPlugin>('Dictation') : null;

/**
 * Dictado en español. En Android usa el reconocimiento de voz del sistema (un plugin propio, sin
 * permiso de micrófono para la app); en el navegador, la API de voz si existe. Si no hay ninguna,
 * `available` es false y la pantalla oculta el botón.
 */
@Injectable({ providedIn: 'root' })
export class DictationService {
  private recognition: BrowserRecognition | null = null;

  readonly available = nativePlugin !== null || DictationService.browserApi() !== null;

  /** El texto dictado; null si la persona cerró el cuadro sin hablar. Lanza si no se puede dictar. */
  async dictate(): Promise<string | null> {
    if (nativePlugin) {
      try {
        const { text } = await nativePlugin.start({ language: LANGUAGE, prompt: 'Habla ahora' });
        return text.trim() || null;
      } catch (error) {
        if ((error as { message?: string }).message === 'cancelled') return null;
        throw new Error('Este móvil no tiene reconocimiento de voz disponible.');
      }
    }
    return this.dictateInBrowser();
  }

  /** Para el dictado del navegador mientras escucha. */
  stop(): void {
    this.recognition?.stop();
  }

  private dictateInBrowser(): Promise<string | null> {
    const Api = DictationService.browserApi();
    if (!Api) return Promise.reject(new Error('Este navegador no permite dictar.'));

    return new Promise((resolve, reject) => {
      const recognition = new Api();
      this.recognition = recognition;
      recognition.lang = LANGUAGE;
      recognition.interimResults = false;
      recognition.maxAlternatives = 1;

      let text: string | null = null;
      recognition.onresult = event => {
        text = Array.from(event.results)
          .map(result => result[0].transcript)
          .join(' ')
          .trim() || null;
      };
      recognition.onerror = event => {
        // «no-speech» y «aborted»: no dijo nada o paró él; no es un fallo
        if (event.error === 'no-speech' || event.error === 'aborted') return;
        reject(new Error(event.error === 'not-allowed' ? 'Permite el micrófono para dictar.' : 'No se pudo dictar.'));
      };
      recognition.onend = () => {
        this.recognition = null;
        resolve(text);
      };
      recognition.start();
    });
  }

  private static browserApi(): (new () => BrowserRecognition) | null {
    const w = window as unknown as Record<string, unknown>;
    return (w['SpeechRecognition'] ?? w['webkitSpeechRecognition'] ?? null) as (new () => BrowserRecognition) | null;
  }
}
