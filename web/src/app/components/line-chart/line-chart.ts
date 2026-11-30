import {
  Component, ElementRef, OnDestroy, afterNextRender, effect, input, viewChild,
} from '@angular/core';
import {
  CategoryScale, Chart, Filler, LineController, LineElement, LinearScale, PointElement, Tooltip,
} from 'chart.js';

// Solo se registra lo que se usa: así el paquete final pesa menos
Chart.register(LineController, LineElement, PointElement, LinearScale, CategoryScale, Filler, Tooltip);

export interface ChartPoint {
  time: string; // ISO UTC
  value: number;
}

@Component({
  selector: 'app-line-chart',
  templateUrl: './line-chart.html',
  styleUrl: './line-chart.css',
})
export class LineChart implements OnDestroy {
  readonly title = input.required<string>();
  readonly unit = input('');
  readonly color = input('#2563eb');
  readonly points = input.required<ChartPoint[]>();

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private chart: Chart | null = null;

  constructor() {
    afterNextRender(() => {
      this.chart = new Chart(this.canvas().nativeElement, {
        type: 'line',
        data: {
          labels: [],
          datasets: [{
            data: [],
            borderColor: this.color(),
            backgroundColor: this.color() + '22',
            fill: true,
            pointRadius: 0,
            borderWidth: 2,
            tension: 0.25,
          }],
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          animation: false, // con datos cada 3 s, animar cada punto solo estorba
          plugins: { tooltip: { intersect: false, mode: 'index' } },
          scales: {
            x: { ticks: { maxTicksLimit: 6, maxRotation: 0 } },
            y: { beginAtZero: true },
          },
        },
      });
      this.refresh(this.points());
    });

    effect(() => this.refresh(this.points()));
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
    this.chart = null;
  }

  private refresh(points: ChartPoint[]): void {
    const chart = this.chart;
    if (!chart) return; // aún no se creó; afterNextRender lo vuelve a llamar

    const dataset = chart.data.datasets[0];
    dataset.borderColor = this.color();
    dataset.backgroundColor = this.color() + '22';

    chart.data.labels = points.map((p) =>
      new Date(p.time).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' }),
    );
    dataset.data = points.map((p) => p.value);
    chart.update('none');
  }
}