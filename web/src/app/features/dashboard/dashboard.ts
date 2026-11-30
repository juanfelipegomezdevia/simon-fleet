import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { Tarjeta } from '../../components/tarjeta/tarjeta';
import { AuthService } from '../../core/auth.service';
import { FleetStore } from '../../core/fleet.store';
import { RealtimeService } from '../../core/realtime.service';
import { FleetMap } from './fleet-map/fleet-map';
import { HistoryPanel } from './history-panel/history-panel';
import { AlertsStore } from '../../core/alerts.store';
import { AlertsPanel } from './alerts-panel/alerts-panel';
import { DatePipe } from '@angular/common';

@Component({
  selector: 'app-dashboard',
  imports: [FleetMap, Tarjeta, HistoryPanel, AlertsPanel, DatePipe],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
})
export class Dashboard implements OnInit, OnDestroy {
  protected readonly auth = inject(AuthService);
  protected readonly fleet = inject(FleetStore);
  protected readonly realtime = inject(RealtimeService);
  protected readonly alerts = inject(AlertsStore);
protected readonly showAlerts = signal(false);

  protected readonly selectedId = signal<number | null>(null);

  protected readonly stateLabel = computed(() => {
    switch (this.realtime.state()) {
      case 'online': return 'En vivo';
      case 'connecting': return 'Conectando…';
      default: return 'Sin conexión';
    }
  });
  protected readonly selectedDevice = computed(
  () => this.fleet.devices().find((d) => d.id === this.selectedId()) ?? null,
);

  ngOnInit(): void {
  void this.fleet.start();
  void this.alerts.start();
}

  ngOnDestroy(): void {
  this.alerts.stop();
  this.fleet.stop();
}
}