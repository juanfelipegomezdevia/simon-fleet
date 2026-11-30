import { Injectable, effect, inject, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { AuthService } from './auth.service';
import { DevicesApi } from './devices-api';
import { LiveDevice, Reading, ServerMessage } from './models';
import { OfflineCache } from './offline-cache';
import { RealtimeService } from './realtime.service';

const SAVE_EVERY_MS = 5000;

@Injectable({ providedIn: 'root' })
export class FleetStore {
  private readonly api = inject(DevicesApi);
  private readonly auth = inject(AuthService);
  private readonly cache = inject(OfflineCache);
  private readonly realtime = inject(RealtimeService);

  private sub: Subscription | null = null;
  private started = false;
  private saveTimer: ReturnType<typeof setTimeout> | null = null;

  private readonly _devices = signal<LiveDevice[]>([]);
  readonly devices = this._devices.asReadonly();
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  // Distinto de null = se están mostrando datos guardados (y a qué hora se guardaron)
  readonly cachedAt = signal<number | null>(null);

  // Última lectura recibida en vivo; las gráficas la usan para añadir puntos
  private readonly _liveReading = signal<{ deviceId: number; reading: Reading } | null>(null);
  readonly liveReading = this._liveReading.asReadonly();

  constructor() {
    // Al recuperarse el WebSocket se recarga por REST lo que ocurrió mientras estuvimos fuera
    effect(() => {
      if (this.realtime.reconnects() === 0) return;
      untracked(() => {
        if (this.started) void this.load();
      });
    });
  }

  async start(): Promise<void> {
    this.started = true;
    this.sub?.unsubscribe();
    this.sub = this.realtime.messages$.subscribe((m) => this.apply(m));

    await this.load();       // primero el estado inicial (caché + REST)
    this.realtime.connect(); // y después los cambios en vivo
  }

  stop(): void {
    this.started = false;
    this.sub?.unsubscribe();
    this.sub = null;
    if (this.saveTimer) clearTimeout(this.saveTimer);
    this.saveTimer = null;
    this.realtime.disconnect();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      // 1. Lo guardado se muestra de inmediato (solo si aún no hay nada en pantalla)
      if (this._devices().length === 0) {
        const cached = await this.cache.get<LiveDevice[]>(this.cacheKey());
        if (cached && this._devices().length === 0) {
          this._devices.set(cached.value);
          this.cachedAt.set(cached.savedAt);
        }
      }

      // 2. Lo fresco reemplaza a lo guardado
      const previous = new Map(this._devices().map((d) => [d.id, d.prediction]));
      const devices = await this.api.list();
      this._devices.set(devices.map((d) => ({ ...d, prediction: previous.get(d.id) ?? null })));
      this.cachedAt.set(null);
      this.persistSoon();
    } catch {
      // Sin servidor: si hay datos guardados en pantalla no es un error, es modo offline
      if (this._devices().length === 0) this.error.set('No se pudieron cargar los dispositivos.');
    } finally {
      this.loading.set(false);
    }
  }

  private apply(m: ServerMessage): void {
    if (m.type === 'reading') {
      this._liveReading.set({ deviceId: m.deviceId, reading: m.reading });
      this.cachedAt.set(null); // llegan datos vivos
      this._devices.update((list) =>
        list.map((d) =>
          d.id === m.deviceId
            ? { ...d, code: m.deviceCode, lastReading: m.reading, prediction: m.prediction }
            : d,
        ),
      );
      this.persistSoon();
    } else if (m.type === 'alert') {
      this._devices.update((list) =>
        list.map((d) => (d.id === m.deviceId ? { ...d, hasActiveAlert: m.action === 'Open' } : d)),
      );
    }
  }

  // Guarda como máximo una vez cada 5 s, aunque lleguen lecturas cada 3 s
  private persistSoon(): void {
    if (this.saveTimer) return;
    this.saveTimer = setTimeout(() => {
      this.saveTimer = null;
      if (this.cachedAt() === null) void this.cache.set(this.cacheKey(), this._devices());
    }, SAVE_EVERY_MS);
  }

  // La clave lleva el usuario: otro usuario nunca lee esta entrada
  private cacheKey(): string {
    return `${this.auth.session()?.username ?? 'anon'}:devices`;
  }
}