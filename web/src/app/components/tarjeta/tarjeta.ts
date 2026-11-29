import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { LiveDevice } from '../../core/models';

@Component({
  selector: 'app-tarjeta',
  imports: [DatePipe, DecimalPipe],
  templateUrl: './tarjeta.html',
  styleUrl: './tarjeta.css',
})
export class Tarjeta {
  readonly device = input.required<LiveDevice>();
  readonly isAdmin = input(false);
  readonly active = input(false);
  readonly picked = output<number>();

  protected readonly fuelPercent = computed(() => {
    const d = this.device();
    if (!d.lastReading || d.tankCapacityLiters <= 0) return 0;
    return Math.min(100, Math.max(0, (d.lastReading.fuelLiters / d.tankCapacityLiters) * 100));
  });
}