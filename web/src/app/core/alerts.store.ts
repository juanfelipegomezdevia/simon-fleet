import { Injectable, computed, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { AuthService } from './auth.service';
import { DevicesApi } from './devices-api';
import { AlertItem, AlertMessage, ServerMessage } from './models';
import { RealtimeService } from './realtime.service';

const TOAST_MS = 6000;

@Injectable({ providedIn: 'root' })
export class AlertsStore {
  private readonly api = inject(DevicesApi);
  private readonly auth = inject(AuthService);
  private readonly realtime = inject(RealtimeService);
  private sub: Subscription | null = null;
  private toastTimer: ReturnType<typeof setTimeout> | null = null;

  private readonly _alerts = signal<AlertItem[]>([]);
  readonly alerts = this._alerts.asReadonly();
  readonly activeCount = computed(() => this._alerts().filter((a) => a.resolvedAt === null).length);

  readonly error = signal<string | null>(null);
  readonly toast = signal<AlertMessage | null>(null);

  async start(): Promise<void> {
    if (!this.auth.isAdmin()) return; // un user nunca pide ni escucha alertas

    this.sub?.unsubscribe();
    this.sub = this.realtime.messages$.subscribe((m) => this.apply(m));
    await this.load();
  }

  stop(): void {
    this.sub?.unsubscribe();
    this.sub = null;
    if (this.toastTimer) clearTimeout(this.toastTimer);
    this.toast.set(null);
  }

  async load(): Promise<void> {
    this.error.set(null);
    try {
      this._alerts.set(await this.api.alerts());
    } catch {
      this.error.set('No se pudieron cargar las alertas.');
    }
  }

  dismissToast(): void {
    this.toast.set(null);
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
  }

  private showToast(m: AlertMessage): void {
    this.toast.set(m);
    if (this.toastTimer) clearTimeout(this.toastTimer);
    this.toastTimer = setTimeout(() => this.toast.set(null), TOAST_MS);
  }
}