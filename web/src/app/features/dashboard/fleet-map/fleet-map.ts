import {
  Component, ElementRef, OnDestroy, afterNextRender, effect, input, output, signal, viewChild,
} from '@angular/core';
import { LngLatBounds, Map as MapLibreMap, Marker, NavigationControl } from 'maplibre-gl';
import { MAP_CENTER, MAP_STYLE, MAP_ZOOM } from '../../../core/config';
import { LiveDevice } from '../../../core/models';

// Ícono de camión (Material Design, SVG fijo). Es un texto constante nuestro, no datos del usuario.
const TRUCK_SVG = `
<svg viewBox="0 0 24 24" aria-hidden="true">
  <path d="M20 8h-3V4H3c-1.1 0-2 .9-2 2v11h2c0 1.66 1.34 3 3 3s3-1.34 3-3h6c0 1.66 1.34 3 3 3s3-1.34 3-3h2v-5l-3-4zM6 18.5c-.83 0-1.5-.67-1.5-1.5s.67-1.5 1.5-1.5 1.5.67 1.5 1.5-.67 1.5-1.5 1.5zm13.5-9l1.96 2.5H17V9.5h2.5zm-1.5 9c-.83 0-1.5-.67-1.5-1.5s.67-1.5 1.5-1.5 1.5.67 1.5 1.5-.67 1.5-1.5 1.5z"/>
</svg>`;

@Component({
  selector: 'app-fleet-map',
  templateUrl: './fleet-map.html',
  styleUrl: './fleet-map.css',
})
export class FleetMap implements OnDestroy {
  readonly devices = input.required<LiveDevice[]>();
  readonly selectedId = input<number | null>(null);
  readonly selected = output<number>();

  protected readonly baseMapFailed = signal(false);

  private readonly container = viewChild.required<ElementRef<HTMLDivElement>>('container');
  private map: MapLibreMap | null = null;
  private readonly markers = new Map<number, { marker: Marker; el: HTMLElement }>();
  private fitted = false;

  constructor() {
    // El mapa solo se puede crear cuando el <div> ya existe en pantalla
    afterNextRender(() => {
      this.initMap();
      this.sync(this.devices(), this.selectedId());
    });

    // Cada vez que cambian los dispositivos o la selección, se actualizan los marcadores
    effect(() => this.sync(this.devices(), this.selectedId()));
  }

  ngOnDestroy(): void {
    this.map?.remove(); // libera WebGL y listeners; sin esto hay fugas de memoria
    this.map = null;
    this.markers.clear();
  }

  private initMap(): void {
    const map = new MapLibreMap({
      container: this.container().nativeElement,
      style: MAP_STYLE,
      center: MAP_CENTER,
      zoom: MAP_ZOOM,
    });
    map.addControl(new NavigationControl({ showCompass: false }), 'top-right');

    // Sin internet los mosaicos no cargan: lo avisamos, pero los marcadores siguen funcionando
    map.on('error', () => this.baseMapFailed.set(true));
    map.on('sourcedata', (e) => {
      if (e.isSourceLoaded) this.baseMapFailed.set(false);
    });

    this.map = map;
  }

  private sync(devices: LiveDevice[], selectedId: number | null): void {
    const map = this.map;
    if (!map) return; // todavía no se creó; afterNextRender lo vuelve a llamar

    const seen = new Set<number>();
    const bounds = new LngLatBounds();

    for (const d of devices) {
      const r = d.lastReading;
      if (!r) continue; // sin lectura no hay posición que dibujar
      seen.add(d.id);

      let entry = this.markers.get(d.id);
      if (!entry) {
        const el = document.createElement('div');
        el.className = 'fleet-marker';
        el.innerHTML = TRUCK_SVG;
        el.addEventListener('click', (ev) => {
          ev.stopPropagation();
          this.selected.emit(d.id);
        });
        entry = { el, marker: new Marker({ element: el }).setLngLat([r.longitude, r.latitude]).addTo(map) };
        this.markers.set(d.id, entry);
      }

      entry.marker.setLngLat([r.longitude, r.latitude]);
      entry.el.title = d.name; // title (texto), nunca innerHTML
      entry.el.classList.toggle('alert', d.hasActiveAlert === true);
      entry.el.classList.toggle('selected', d.id === selectedId);
      bounds.extend([r.longitude, r.latitude]);
    }

    // Si un dispositivo desaparece de la lista, se quita su marcador
    for (const [id, entry] of this.markers) {
      if (!seen.has(id)) {
        entry.marker.remove();
        this.markers.delete(id);
      }
    }

    // Se encuadra una sola vez; después no movemos la cámara para no pelear con el usuario
    if (!this.fitted && !bounds.isEmpty()) {
      map.fitBounds(bounds, { padding: 80, maxZoom: 15, duration: 0 });
      this.fitted = true;
    }
  }
}