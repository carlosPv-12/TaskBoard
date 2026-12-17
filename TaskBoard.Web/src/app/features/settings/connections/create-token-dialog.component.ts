import { Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ConnectionService, CreatedApiToken, SCOPES } from './connection.service';

type Template = 'claude' | 'read' | 'publish' | 'custom';

/** Publicar el APK no es cosa de Claude: ese permiso solo se da a propósito. */
const CLAUDE_SCOPES = SCOPES.map(s => s.value).filter(v => v !== 'app:publish');

/** Crear un token. Al terminar enseña el token, que no se puede volver a ver. */
@Component({
  selector: 'app-create-token-dialog',
  imports: [
    FormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule
  ],
  template: `
    @if (created(); as token) {
      <h2 mat-dialog-title>Tu token</h2>
      <mat-dialog-content>
        <p class="warn">Cópialo ahora. No se volverá a mostrar.</p>
        <code>{{ token.token }}</code>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" (click)="ref.close(true)">Cerrar</button>
        <button mat-flat-button type="button" (click)="copy(token.token)">Copiar</button>
      </mat-dialog-actions>
    } @else {
      <h2 mat-dialog-title>Crear token</h2>
      <mat-dialog-content class="form">
        <mat-form-field appearance="outline">
          <mat-label>Nombre</mat-label>
          <input matInput [ngModel]="name()" (ngModelChange)="name.set($event)" maxlength="60" placeholder="Conector Claude" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Permisos</mat-label>
          <mat-select [ngModel]="template()" (ngModelChange)="setTemplate($event)">
            <mat-option value="claude">Conector de Claude (todo)</mat-option>
            <mat-option value="read">Solo lectura</mat-option>
            <mat-option value="publish">Publicar la app</mat-option>
            <mat-option value="custom">Personalizado</mat-option>
          </mat-select>
        </mat-form-field>

        @if (template() === 'custom') {
          <div class="scopes">
            @for (scope of scopes; track scope.value) {
              <mat-checkbox [checked]="selected().has(scope.value)" (change)="toggle(scope.value)">
                {{ scope.label }}
              </mat-checkbox>
            }
          </div>
        }

        <mat-form-field appearance="outline">
          <mat-label>Caduca en</mat-label>
          <mat-select [(ngModel)]="days">
            <mat-option [value]="30">30 días</mat-option>
            <mat-option [value]="90" [disabled]="publishes()">90 días</mat-option>
            <mat-option [value]="365" [disabled]="publishes()">1 año</mat-option>
          </mat-select>
          @if (publishes()) {
            <mat-hint>Para publicar la app, 30 días como máximo.</mat-hint>
          }
        </mat-form-field>

        @if (error(); as message) {
          <p class="warn" role="alert">{{ message }}</p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Cancelar</button>
        <button mat-flat-button type="button" (click)="create()" [disabled]="!canCreate()">Crear</button>
      </mat-dialog-actions>
    }
  `,
  styles: `
    .form {
      display: flex;
      flex-direction: column;
    }
    .scopes {
      display: flex;
      flex-direction: column;
      margin-bottom: 16px;
    }
    code {
      display: block;
      padding: 12px;
      border-radius: 10px;
      background: var(--tb-fill);
      font-size: 14px;
      overflow-wrap: anywhere;
      user-select: all;
    }
    .warn {
      color: var(--mat-sys-error);
    }
  `
})
export class CreateTokenDialogComponent {
  protected readonly ref = inject<MatDialogRef<CreateTokenDialogComponent, boolean>>(MatDialogRef);
  private readonly service = inject(ConnectionService);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly scopes = SCOPES;
  protected readonly template = signal<Template>('claude');
  protected readonly selected = signal<ReadonlySet<string>>(new Set(CLAUDE_SCOPES));
  protected readonly created = signal<CreatedApiToken | null>(null);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly name = signal('Conector Claude');
  protected days = 90;

  protected readonly publishes = computed(() => this.selected().has('app:publish'));

  protected readonly canCreate = computed(
    () => this.name().trim().length >= 2 && this.selected().size > 0 && !this.saving()
  );

  protected setTemplate(template: Template): void {
    this.template.set(template);
    if (template !== 'custom') {
      const values =
        template === 'publish'
          ? ['app:publish']
          : CLAUDE_SCOPES.filter(v => template === 'claude' || v.endsWith(':read'));
      this.selected.set(new Set(values));
    }
    this.limitDays();
  }

  protected toggle(scope: string): void {
    const next = new Set(this.selected());
    if (!next.delete(scope)) next.add(scope);
    this.selected.set(next);
    this.limitDays();
  }

  private limitDays(): void {
    if (this.publishes()) this.days = 30;
  }

  protected create(): void {
    this.saving.set(true);
    this.error.set(null);
    this.service
      .create({ name: this.name().trim(), scopes: [...this.selected()], days: this.days })
      .subscribe({
        next: token => {
          // Desde aquí, cerrar tocando fuera perdería el token sin querer
          this.ref.disableClose = true;
          this.created.set(token);
        },
        error: (error: HttpErrorResponse) => {
          this.saving.set(false);
          this.error.set(error.error?.error ?? 'No se pudo crear el token.');
        }
      });
  }

  protected copy(token: string): void {
    navigator.clipboard.writeText(token).then(
      () => this.snackBar.open('Copiado', 'Vale', { duration: 2000 }),
      () => this.snackBar.open('No se pudo copiar: selecciónalo a mano.', 'Cerrar', { duration: 4000 })
    );
  }
}
