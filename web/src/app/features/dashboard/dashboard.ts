
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnDestroy, OnInit, computed, inject } from '@angular/core';
import { AuthService } from '../../core/auth.service';
import { FleetStore } from '../../core/fleet.store';
import { RealtimeService } from '../../core/realtime.service';

@Component({
  selector: 'app-dashboard',
  imports: [DatePipe, DecimalPipe],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
})
export class Dashboard implements OnInit, OnDestroy {
  protected readonly auth = inject(AuthService);
  protected readonly fleet = inject(FleetStore);
  protected readonly realtime = inject(RealtimeService);

  protected readonly stateLabel = computed(() => {
    switch (this.realtime.state()) {
      case 'online': return 'En vivo';
      case 'connecting': return 'Conectando…';
      default: return 'Sin conexión';
    }
  });

  ngOnInit(): void {
    void this.fleet.start();
  }

  ngOnDestroy(): void {
    this.fleet.stop();
  }
}