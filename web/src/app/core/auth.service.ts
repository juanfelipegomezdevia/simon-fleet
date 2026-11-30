import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { API_URL } from './config';
import { LoginResponse, Session } from './models';
import { OfflineCache } from './offline-cache';

const STORAGE_KEY = 'fleet.session';

// Lee el campo "exp" del payload del JWT (solo lectura, la validación la hace la API)
function readExpiry(token: string): number | null {
  try {
    const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const exp = JSON.parse(atob(payload)).exp;
    return typeof exp === 'number' ? exp * 1000 : null;
  } catch {
    return null;
  }
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly cache = inject(OfflineCache);

  private readonly _session = signal<Session | null>(this.load());

  readonly session = this._session.asReadonly();
  readonly isAdmin = computed(() => this._session()?.role === 'Admin');

  get token(): string | null {
    return this._session()?.token ?? null;
  }

  // Comprueba la hora en el momento de la llamada, no solo si hay sesión guardada
  hasValidSession(): boolean {
    const s = this._session();
    return s !== null && s.expiresAt > Date.now();
  }

  async login(username: string, password: string): Promise<void> {
    const res = await firstValueFrom(
      this.http.post<LoginResponse>(`${API_URL}/api/auth/login`, { username, password }),
    );

    const expiresAt = readExpiry(res.token);
    if (expiresAt === null) throw new Error('Token sin fecha de vencimiento');

    const session: Session = { ...res, expiresAt };
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    this._session.set(session);
  }

  logout(): void {
    void this.cache.clear();
    localStorage.removeItem(STORAGE_KEY);
    this._session.set(null);
    void this.router.navigate(['/login']);
  }

  private load(): Session | null {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) return null;
      const s = JSON.parse(raw) as Session;
      return s.expiresAt > Date.now() ? s : null;
    } catch {
      return null;
    }
  }
}