import type { StyleSpecification } from 'maplibre-gl';

export const MAP_STYLE: StyleSpecification = {
  version: 8,
  sources: {
    osm: {
      type: 'raster',
      tiles: ['https://tile.openstreetmap.org/{z}/{x}/{y}.png'],
      tileSize: 256,
      maxzoom: 19,
      attribution: '© OpenStreetMap contributors',
    },
  },
  layers: [{ id: 'osm', type: 'raster', source: 'osm' }],
};

export const API_URL = 'https://localhost:7212';
export const WS_URL = 'wss://localhost:7212/ws';




// Bogotá
export const MAP_CENTER: [number, number] = [-74.072, 4.711]; // [longitud, latitud]
export const MAP_ZOOM = 11;