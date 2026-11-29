import { Injectable, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { DevicesApi } from './devices-api';
import { LiveDevice, Reading, ServerMessage } from './models';
import { RealtimeService } from './realtime.service';

@Injectable({ providedIn: 'root' })
export class FleetStore {
  private readonly api = inject(DevicesApi);
  private readonly realtime = inject(RealtimeService);
// Última lectura recibida en vivo; las gráficas la usan para añadir puntos
  private readonly _liveReading = signal<{ deviceId: number; reading: Reading } | null>(null);
  readonly liveReading = this._liveReading.asReadonly();

  private sub: Subscription | null = null;

  private readonly _devices = signal<LiveDevice[]>([]);
  readonly devices = this._devices.asReadonly();
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  async start(): Promise<void> {
    this.sub?.unsubscribe();
    this.sub = this.realtime.messages$.subscribe((m) => this.apply(m));

    await this.load();       // primero el estado inicial por REST
    this.realtime.connect(); // y después los cambios en vivo
  }

  stop(): void {
    this.sub?.unsubscribe();
    this.sub = null;
    this.realtime.disconnect();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const devices = await this.api.list();
      this._devices.set(devices.map((d) => ({ ...d, prediction: null })));
    } catch {
      this.error.set('No se pudieron cargar los dispositivos.');
    } finally {
      this.loading.set(false);
    }
  }

  private apply(m: ServerMessage): void {
    if (m.type === 'reading') {
      this._devices.update((list) =>
        list.map((d) =>
          d.id === m.deviceId
            ? { ...d, code: m.deviceCode, lastReading: m.reading, prediction: m.prediction }
            : d,
        ),
      );
    } else if (m.type === 'alert') {
      this._devices.update((list) =>
        list.map((d) => (d.id === m.deviceId ? { ...d, hasActiveAlert: m.action === 'Open' } : d)),
      );
    }
  }
}