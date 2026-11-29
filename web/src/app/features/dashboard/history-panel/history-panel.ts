import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { ChartPoint, LineChart } from '../../../components/line-chart/line-chart';
import { DevicesApi } from '../../../core/devices-api';
import { FleetStore } from '../../../core/fleet.store';
import { Reading } from '../../../core/models';


const HISTORY_MINUTES = 60;
const MAX_POINTS = 1500; // tope en memoria: con lecturas cada 3 s, una hora son ~1200

@Component({
  selector: 'app-history-panel',
  imports: [LineChart],
  templateUrl: './history-panel.html',
  styleUrl: './history-panel.css',
})
export class HistoryPanel {
  readonly deviceId = input.required<number>();
  readonly deviceName = input('');

  private readonly api = inject(DevicesApi);
  private readonly fleet = inject(FleetStore);

  protected readonly readings = signal<Reading[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected get speedPoints(): ChartPoint[] {
    return this.readings().map((r) => ({ time: r.timestamp, value: r.speedKmh }));
  }
  protected get fuelPoints(): ChartPoint[] {
    return this.readings().map((r) => ({ time: r.timestamp, value: r.fuelLiters }));
  }

  constructor() {
    // Al cambiar de camión se vuelve a cargar el historial
    effect(() => {
      const id = this.deviceId();
      untracked(() => void this.load(id));
    });

    // Cada lectura en vivo del camión seleccionado se agrega al final
    effect(() => {
      const live = this.fleet.liveReading();
      if (!live || live.deviceId !== untracked(() => this.deviceId())) return;

      untracked(() =>
        this.readings.update((list) => {
          const last = list[list.length - 1];
          if (last && last.timestamp >= live.reading.timestamp) return list; // duplicada o vieja
          const next = [...list, live.reading];
          return next.length > MAX_POINTS ? next.slice(next.length - MAX_POINTS) : next;
        }),
      );
    });
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    this.readings.set([]);
    try {
      const data = await this.api.history(id, HISTORY_MINUTES);
      if (id !== this.deviceId()) return; // el usuario ya eligió otro camión: se descarta
      this.readings.set(data);
    } catch {
      if (id === this.deviceId()) this.error.set('No se pudo cargar el historial.');
    } finally {
      if (id === this.deviceId()) this.loading.set(false);
    }
  }
}