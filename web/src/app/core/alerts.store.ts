import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { AuthService } from './auth.service';
import { DevicesApi } from './devices-api';
import { AlertItem, AlertMessage, ServerMessage } from './models';
import { OfflineCache } from './offline-cache';
import { RealtimeService } from './realtime.service';

const TOAST_MS = 6000;

@Injectable({ providedIn: 'root' })
export class AlertsStore {
  private readonly api = inject(DevicesApi);
  private readonly auth = inject(AuthService);
  private readonly cache = inject(OfflineCache);
  private readonly realtime = inject(RealtimeService);

  private sub: Subscription | null = null;
  private toastTimer: ReturnType<typeof setTimeout> | null = null;
  private started = false;

  private readonly _alerts = signal<AlertItem[]>([]);
  readonly alerts = this._alerts.asReadonly();
  readonly activeCount = computed(() => this._alerts().filter((a) => a.resolvedAt === null).length);

  readonly error = signal<string | null>(null);
  readonly toast = signal<AlertMessage | null>(null);

  constructor() {
    // Tras una caída del WebSocket se recargan las alertas para rellenar el hueco
    effect(() => {
      if (this.realtime.reconnects() === 0) return;
      untracked(() => {
        if (this.started) void this.load();
      });
    });
  }

  async start(): Promise<void> {
    if (!this.auth.isAdmin()) return; // un user nunca pide ni escucha alertas
    this.started = true;
    this.sub?.unsubscribe();
    this.sub = this.realtime.messages$.subscribe((m) => this.apply(m));
    await this.load();
  }

  stop(): void {
    this.started = false;
    this.sub?.unsubscribe();
    this.sub = null;
    if (this.toastTimer) clearTimeout(this.toastTimer);
    this.toast.set(null);
  }

  async load(): Promise<void> {
    this.error.set(null);

    if (this._alerts().length === 0) {
      const cached = await this.cache.get<AlertItem[]>(this.key());
      if (cached && this._alerts().length === 0) this._alerts.set(cached.value);
    }

    try {
      this._alerts.set(await this.api.alerts());
      void this.cache.set(this.key(), this._alerts());
    } catch {
      if (this._alerts().length === 0) this.error.set('No se pudieron cargar las alertas.');
    }
  }

  dismissToast(): void {
    this.toast.set(null);
  }

  private key(): string {
    return `${this.auth.session()?.username ?? 'anon'}:alerts`;
  }

  private apply(m: ServerMessage): void {
    if (m.type !== 'alert') return;

    if (m.action === 'Open') {
      this._alerts.update((list) => [
        {
          id: -Date.now(), // id temporal; se reemplaza al recargar desde el servidor
          deviceId: m.deviceId,
          deviceCode: m.deviceCode,
          deviceName: m.deviceName,
          createdAt: m.at,
          resolvedAt: null,
          fuelLiters: m.fuelLiters,
          autonomyHours: m.autonomyHours,
        },
        ...list,
      ]);
      this.showToast(m);
    } else {
      // Resolve: se cierra la alerta activa de ese dispositivo
      this._alerts.update((list) =>
        list.map((a) => (a.deviceId === m.deviceId && a.resolvedAt === null ? { ...a, resolvedAt: m.at } : a)),
      );
    }
    void this.cache.set(this.key(), this._alerts());
  }

  private showToast(m: AlertMessage): void {
    this.toast.set(m);
    if (this.toastTimer) clearTimeout(this.toastTimer);
    this.toastTimer = setTimeout(() => this.toast.set(null), TOAST_MS);
  }
}