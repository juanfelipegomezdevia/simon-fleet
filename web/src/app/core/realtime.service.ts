import { Injectable, inject, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { AuthService } from './auth.service';
import { WS_URL } from './config';
import { ServerMessage } from './models';

export type ConnectionState = 'connecting' | 'online' | 'offline';

const BASE_DELAY_MS = 1000;
const MAX_DELAY_MS = 30000;

@Injectable({ providedIn: 'root' })
export class RealtimeService {
  private readonly auth = inject(AuthService);

  private socket: WebSocket | null = null;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private attempts = 0;
  private wanted = false; // ¿queremos estar conectados?

  private readonly _messages = new Subject<ServerMessage>();
  readonly messages$ = this._messages.asObservable();

  readonly state = signal<ConnectionState>('offline');
    // Sube cada vez que el WebSocket se recupera tras una caída. Los stores lo usan para re-sincronizar
  readonly reconnects = signal(0);
  private hadDrop = false;

  constructor() {
    // Si el navegador recupera la red, no esperamos el backoff: reintentamos ya
    window.addEventListener('online', () => this.retryNow());
  }

  connect(): void {
    if (this.wanted) return;
    this.wanted = true;
    this.open();
  }

  disconnect(): void {
    this.wanted = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    const ws = this.socket;
    this.socket = null; // se anula antes de cerrar para que onclose no reconecte
    ws?.close();
    this.state.set('offline');
    this.attempts = 0;
    this.hadDrop = false;
  }

  private open(): void {
    const token = this.auth.token;
    if (!token || !this.auth.hasValidSession()) {
      this.disconnect();
      this.auth.logout();
      return;
    }

    this.state.set('connecting');
    const ws = new WebSocket(WS_URL);
    this.socket = ws;

    // El servidor exige el token como PRIMER mensaje (no va en la URL)
    ws.onopen = () => ws.send(JSON.stringify({ type: 'auth', token }));

    ws.onmessage = (e) => {
      let msg: ServerMessage;
      try {
        msg = JSON.parse(e.data) as ServerMessage;
      } catch {
        return; // mensaje que no entendemos: se ignora
      }
      if (msg.type === 'ready') {
        this.attempts = 0;
        this.state.set('online');
        if (this.hadDrop) {
          this.hadDrop = false;
          this.reconnects.update((n) => n + 1);
        }
      }
      this._messages.next(msg);
    };

    ws.onclose = () => {
      if (this.socket !== ws) return;
      this.socket = null;
      this.state.set('offline');
      if (this.wanted) {
        this.hadDrop = true;
        this.scheduleReconnect();
      }
    };
  }

  private scheduleReconnect(): void {
    // 1 s, 2 s, 4 s, 8 s... hasta 30 s, con aleatoriedad para no reconectar todos a la vez
    const base = Math.min(MAX_DELAY_MS, BASE_DELAY_MS * 2 ** this.attempts);
    const delay = base * (0.5 + Math.random() / 2);
    this.attempts++;
    this.timer = setTimeout(() => this.open(), delay);
  }

  private retryNow(): void {
  if (!this.wanted || this.socket) return; // no queremos conexión, o ya hay un intento en curso
  if (this.timer) clearTimeout(this.timer);
  this.timer = null;
  this.attempts = 0;
  this.open();
}
}