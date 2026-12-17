import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';

export interface ApiToken {
  id: number;
  name: string;
  prefix: string;
  scopes: string[];
  createdAt: string;
  expiresAt: string;
  lastUsedAt: string | null;
  revokedAt: string | null;
}

export interface CreatedApiToken extends ApiToken {
  token: string;
}

export interface AuditEntry {
  at: string;
  tokenName: string;
  tool: string;
  success: boolean;
  durationMs: number;
}

export interface CreateTokenRequest {
  name: string;
  scopes: string[];
  days: number;
}

/** El conector va directo a la API (ese dominio no pasa por nginx). */
export const MCP_URL = 'https://taskboard.capeva26.com/mcp';

export const SCOPES: { value: string; label: string }[] = [
  { value: 'tasks:read', label: 'Ver tareas' },
  { value: 'tasks:write', label: 'Crear y cambiar tareas' },
  { value: 'day:read', label: 'Ver el horario' },
  { value: 'day:write', label: 'Planificar el día' },
  { value: 'time:write', label: 'Registrar tiempo' },
  { value: 'habits:read', label: 'Ver hábitos' },
  { value: 'habits:write', label: 'Marcar y cambiar hábitos' },
  { value: 'gym:read', label: 'Ver gimnasio y cuerpo' },
  { value: 'gym:write', label: 'Cambiar el gimnasio' },
  { value: 'brain:read', label: 'Leer el cerebro' },
  { value: 'brain:write', label: 'Apuntar en el cerebro' },
  { value: 'app:publish', label: 'Publicar la app' }
];

@Injectable({ providedIn: 'root' })
export class ConnectionService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/tokens`;

  getAll(): Observable<ApiToken[]> {
    return this.http.get<ApiToken[]>(this.url);
  }

  create(request: CreateTokenRequest): Observable<CreatedApiToken> {
    return this.http.post<CreatedApiToken>(this.url, request);
  }

  revoke(id: number): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  usage(): Observable<AuditEntry[]> {
    return this.http.get<AuditEntry[]>(`${this.url}/usage`);
  }
}
