import { Component, OnDestroy, effect, inject, input, signal, untracked } from '@angular/core';
import { ChartPoint, LineChart } from '../../../components/line-chart/line-chart';
import { AuthService } from '../../../core/auth.service';
import { DevicesApi } from '../../../core/devices-api';
import { FleetStore } from '../../../core/fleet.store';
import { Reading } from '../../../core/models';
import { OfflineCache } from '../../../core/offline-cache';
import { RealtimeService } from '../../../core/realtime.service';
import { DatePipe } from '@angular/common';

const HISTORY_MINUTES = 60;
const MAX_POINTS = 1500;
const SAVE_EVERY_MS = 15000;

@Component({
  selector: 'app-history-panel',
  imports: [LineChart, DatePipe],
  templateUrl: './history-panel.html',
  styleUrl: './history-panel.css',
})
export class HistoryPanel implements OnDestroy {
  readonly deviceId = input.required<number>();
  readonly deviceName = input('');

  private readonly api = inject(DevicesApi);
  private readonly auth = inject(AuthService);
  private readonly cache = inject(OfflineCache);
  private readonly fleet = inject(FleetStore);
  private readonly realtime = inject(RealtimeService);

  protected readonly readings = signal<Reading[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly cachedAt = signal<number | null>(null);

  private saveTimer: ReturnType<typeof setTimeout> | null = null;

  protected get speedPoints(): ChartPoint[] {
    return this.readings().map((r) => ({ time: r.timestamp, value: r.speedKmh }));
  }
  protected get fuelPoints(): ChartPoint[] {
    return this.readings().map((r) => ({ time: r.timestamp, value: r.fuelLiters }));
  }

  constructor() {
    // Al cambiar de camión se empieza de cero
    effect(() => {
      const id = this.deviceId();
      untracked(() => {
        this.readings.set([]);
        this.cachedAt.set(null);
        void this.load(id);
      });
    });

    // Tras una caída del WebSocket se recarga el historial para rellenar el hueco
    effect(() => {
      if (this.realtime.reconnects() === 0) return;
      untracked(() => void this.load(this.deviceId()));
    });

    // Cada lectura en vivo del camión seleccionado se agrega al final
    effect(() => {
      const live = this.fleet.liveReading();
      if (!live || live.deviceId !== untracked(() => this.deviceId())) return;

      untracked(() => {
        this.readings.update((list) => {
          const last = list[list.length - 1];
          if (last && last.timestamp >= live.reading.timestamp) return list;
          const next = [...list, live.reading];
          return next.length > MAX_POINTS ? next.slice(next.length - MAX_POINTS) : next;
        });
        this.persistSoon(this.deviceId());
      });
    });
  }

  ngOnDestroy(): void {
    if (this.saveTimer) clearTimeout(this.saveTimer);
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      // 1. Lo guardado, solo si no hay nada en pantalla
      if (this.readings().length === 0) {
        const cached = await this.cache.get<Reading[]>(this.key(id));
        if (id !== this.deviceId()) return;
        if (cached && this.readings().length === 0) {
          this.readings.set(cached.value);
          this.cachedAt.set(cached.savedAt);
        }
      }

      // 2. Lo fresco
      const data = await this.api.history(id, HISTORY_MINUTES);
      if (id !== this.deviceId()) return; // el usuario ya eligió otro camión
      this.readings.set(data);
      this.cachedAt.set(null);
      void this.cache.set(this.key(id), data);
    } catch {
      if (id === this.deviceId() && this.readings().length === 0) {
        this.error.set('No se pudo cargar el historial.');
      }
    } finally {
      if (id === this.deviceId()) this.loading.set(false);
    }
  }

  private persistSoon(id: number): void {
    if (this.saveTimer) return;
    this.saveTimer = setTimeout(() => {
      this.saveTimer = null;
      if (id === this.deviceId() && this.cachedAt() === null) {
        void this.cache.set(this.key(id), this.readings());
      }
    }, SAVE_EVERY_MS);
  }

  private key(id: number): string {
    return `${this.auth.session()?.username ?? 'anon'}:history:${id}`;
  }
}