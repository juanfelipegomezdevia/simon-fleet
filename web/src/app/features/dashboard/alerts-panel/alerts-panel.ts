import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, output } from '@angular/core';
import { AlertsStore } from '../../../core/alerts.store';
import { AlertItem } from '../../../core/models';

@Component({
  selector: 'app-alerts-panel',
  imports: [DatePipe, DecimalPipe],
  templateUrl: './alerts-panel.html',
  styleUrl: './alerts-panel.css',
})
export class AlertsPanel {
  protected readonly store = inject(AlertsStore);
  readonly closed = output<void>();

  protected isActive(a: AlertItem): boolean {
    return a.resolvedAt === null;
  }

  // Duración legible de una alerta ya cerrada
  protected duration(a: AlertItem): string {
    if (!a.resolvedAt) return '';
    const minutes = Math.max(0, Math.round((Date.parse(a.resolvedAt) - Date.parse(a.createdAt)) / 60000));
    return minutes < 1 ? 'menos de 1 min' : `${minutes} min`;
  }
}