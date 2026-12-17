import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { filter, forkJoin, switchMap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import {
  ConfirmDialogComponent,
  ConfirmDialogData
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { ApiToken, AuditEntry, ConnectionService, MCP_URL, SCOPES } from './connection.service';
import { CreateTokenDialogComponent } from './create-token-dialog.component';
import { SessionsComponent } from './sessions.component';

const DAY_MS = 86_400_000;

/** Ajustes → Conexiones: los tokens que dejan a Claude usar TaskBoard y las sesiones abiertas. */
@Component({
  selector: 'app-connections',
  imports: [DatePipe, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, SessionsComponent],
  templateUrl: './connections.component.html',
  styleUrls: ['../settings-shared.scss', './connections.component.scss']
})
export class ConnectionsComponent {
  private readonly service = inject(ConnectionService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly mcpUrl = MCP_URL;
  protected readonly claudeCodeCommand =
    `claude mcp add --transport http taskboard ${MCP_URL} --header "Authorization: Bearer <token>"`;

  protected readonly tokens = signal<ApiToken[]>([]);
  protected readonly usage = signal<AuditEntry[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.failed.set(false);
    forkJoin({ tokens: this.service.getAll(), usage: this.service.usage() }).subscribe({
      next: ({ tokens, usage }) => {
        this.tokens.set(tokens);
        this.usage.set(usage);
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      }
    });
  }

  protected scopeLabel(scope: string): string {
    return SCOPES.find(s => s.value === scope)?.label ?? scope;
  }

  protected state(token: ApiToken): 'revoked' | 'expired' | 'soon' | 'ok' {
    if (token.revokedAt) return 'revoked';
    const left = Date.parse(token.expiresAt) - Date.now();
    if (left <= 0) return 'expired';
    return left < 7 * DAY_MS ? 'soon' : 'ok';
  }

  protected create(): void {
    this.dialog
      .open(CreateTokenDialogComponent, { width: '440px' })
      .afterClosed()
      .subscribe(() => this.load());
  }

  protected revoke(token: ApiToken): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        width: '380px',
        data: {
          title: 'Revocar token',
          message: `Lo que use «${token.name}» dejará de poder entrar.`,
          confirmText: 'Revocar',
          destructive: true
        }
      })
      .afterClosed()
      .pipe(
        filter(confirmed => confirmed === true),
        switchMap(() => this.service.revoke(token.id))
      )
      .subscribe({
        next: () => this.load(),
        error: () => this.snackBar.open('No se pudo revocar.', 'Cerrar', { duration: 4000 })
      });
  }

  protected copy(text: string): void {
    navigator.clipboard.writeText(text).then(
      () => this.snackBar.open('Copiado', 'Vale', { duration: 2000 }),
      () => this.snackBar.open('No se pudo copiar.', 'Cerrar', { duration: 4000 })
    );
  }
}
