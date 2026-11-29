export type Role = 'Admin' | 'User';

// Respuesta de POST /api/auth/login
export interface LoginResponse {
  token: string;
  username: string;
  role: Role;
}

// Lo que guardamos en el navegador
export interface Session extends LoginResponse {
  expiresAt: number; // milisegundos desde 1970 (hora en que vence el token)
}

export interface Reading {
  timestamp: string; // ISO en UTC, termina en Z
  latitude: number;
  longitude: number;
  speedKmh: number;
  fuelLiters: number;
  temperatureC: number;
}

// Respuesta de GET /api/devices
export interface Device {
  id: number;
  code: string; // enmascarado si el usuario no es admin
  name: string;
  tankCapacityLiters: number;
  lastReading: Reading | null;
  hasActiveAlert: boolean | null; // null si no eres admin
}

export interface Prediction {
  status: 'InsufficientData' | 'NotConsuming' | 'Ok' | 'Alert';
  consumptionLitersPerHour: number | null;
  autonomyHours: number | null;
}

// Un dispositivo más lo que llega en vivo
export interface LiveDevice extends Device {
  prediction: Prediction | null; // solo admin
}

// Mensajes del WebSocket
export interface ReadyMessage {
  type: 'ready';
  role: Role;
}

export interface ReadingMessage {
  type: 'reading';
  deviceId: number;
  deviceCode: string;
  deviceName: string;
  reading: Reading;
  prediction: Prediction | null;
}

export interface AlertMessage {
  type: 'alert';
  action: 'Open' | 'Resolve';
  deviceId: number;
  deviceCode: string;
  deviceName: string;
  fuelLiters: number;
  autonomyHours: number;
  at: string;
}

export type ServerMessage = ReadyMessage | ReadingMessage | AlertMessage;


// Respuesta de GET /api/alerts (solo admin)
export interface AlertItem {
  id: number;
  deviceId: number;
  deviceCode: string;
  deviceName: string;
  createdAt: string;
  resolvedAt: string | null; // null = activa
  fuelLiters: number;
  autonomyHours: number;
}