import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Observable, filter, switchMap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { SessionDevice, SessionService, Sessions } from './session.service';

const EVENTS: Record<string, string> = {
  recovered: 'Sesión recuperada tras una respuesta perdida',
  reuse: 'Token antiguo reutilizado: se cerraron todas las sesiones',
  'other-device': 'Intento desde otro dispositivo, rechazado'
};

/** Dónde está abierta la cuenta y qué ha pasado con las renovaciones. */
@Component({
  selector: 'app-sessions',
  imports: [DatePipe, MatButtonModule],
  template: `
    <h2 class="group-title">Sesiones</h2>
    <div class="group">
      @if (data(); as sessions) {
        @for (device of sessions.devices; track device.id) {
          <div class="row">
            <span class="row-text">
              <span class="row-title">{{ device.name }}@if (device.current) {<span class="here">este</span>}</span>
              <span class="row-hint">
                Última actividad {{ utc(device.lastSeen) | date: 'd MMM, HH:mm' }}
                @if (device.device) { · {{ device.device }} }
              </span>
            </span>
            <button mat-button type="button" class="close" (click)="close(device)">Cerrar sesión</button>
          </div>
        }
        <button type="button" class="row row-link all" (click)="closeAll()">Cerrar todas</button>
      } @else {
        <div class="row">
          <span class="row-hint">{{ failed() ? 'No se pudieron cargar las sesiones.' : 'Cargando…' }}</span>
        </div>
      }
    </div>
    <p class="hint">Un dispositivo cerrado puede seguir entrando hasta 15 minutos.</p>

    @if (data()?.events; as events) {
      @if (events.length) {
        <h2 class="group-title">Registro de seguridad</h2>
        <div class="group">
          @for (event of events; track $index) {
            <div class="row">
              <span class="row-text">
                <span class="row-title">{{ label(event.type) }}</span>
                <span class="row-hint">
                  {{ utc(event.at) | date: 'd MMM y, HH:mm' }} · {{ event.device ?? 'sin identificar' }}
                  @if (event.ip) { · {{ event.ip }} }
                </span>
              </span>
            </div>
          }
        </div>
      }
    }
  `,
  styleUrls: ['../settings-shared.scss'],
  styles: `
    .row-title, .row-hint { overflow-wrap: anywhere; }
    .here {
      margin-left: 6px; padding: 1px 8px; border-radius: 999px;
      background: var(--tb-accent-soft); color: var(--tb-accent); font-size: 12px;
    }
    .close { flex: none; --mat-button-text-label-text-color: var(--mat-sys-error); }
    .all { border-top: 0.5px solid var(--tb-separator); color: var(--mat-sys-error); }
    .hint { margin: 6px 16px 0; font: 400 12px / 1.4 var(--tb-font); color: var(--tb-ink-2); }
  `
})
export class SessionsComponent {
  private readonly service = inject(SessionService);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly data = signal<Sessions | null>(null);
  protected readonly failed = signal(false);

  constructor() {
    this.load();
  }

  private load(): void {
    this.service.getAll().subscribe({ next: d => this.data.set(d), error: () => this.failed.set(true) });
  }

  protected label(type: string): string {
    return EVENTS[type] ?? type;
  }

  /** El servidor manda UTC sin la «Z». */
  protected utc(date: string): string {
    return date.endsWith('Z') ? date : date + 'Z';
  }

  protected close(device: SessionDevice): void {
    if (device.current) {
      this.confirm('Cerrar sesión', 'Saldrás de TaskBoard en este dispositivo.').subscribe(() => this.auth.logout());
      return;
    }
    this.confirm('Cerrar sesión', `«${device.name}» tendrá que volver a entrar.`)
      .pipe(switchMap(() => this.service.close(device.id)))
      .subscribe({ next: () => this.load(), error: () => this.error() });
  }

  protected closeAll(): void {
    this.confirm('Cerrar todas las sesiones', 'Se cerrará en todos los dispositivos, también en este.')
      .pipe(switchMap(() => this.service.closeAll()))
      .subscribe({ next: () => this.auth.logout(false), error: () => this.error() });
  }

  private confirm(title: string, message: string): Observable<boolean | undefined> {
    return this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '380px',
        data: { title, message, confirmText: 'Cerrar sesión', destructive: true }
      })
      .afterClosed()
      .pipe(filter(confirmed => confirmed === true));
  }

  private error(): void {
    this.snackBar.open('No se pudo cerrar la sesión.', 'Cerrar', { duration: 4000 });
  }
}
