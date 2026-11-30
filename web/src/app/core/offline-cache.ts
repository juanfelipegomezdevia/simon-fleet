import { Injectable } from '@angular/core';
import Dexie, { type Table } from 'dexie';

interface CacheEntry {
  key: string;
  value: unknown;
  savedAt: number; // milisegundos desde 1970
}

class FleetDb extends Dexie {
  cache!: Table<CacheEntry, string>;

  constructor() {
    super('fleet-cache');
    this.version(1).stores({ cache: 'key' }); // 'key' es la clave primaria
  }
}

@Injectable({ providedIn: 'root' })
export class OfflineCache {
  private readonly db = new FleetDb();

  async get<T>(key: string): Promise<{ value: T; savedAt: number } | null> {
    try {
      const entry = await this.db.cache.get(key);
      return entry ? { value: entry.value as T, savedAt: entry.savedAt } : null;
    } catch {
      return null; // IndexedDB puede fallar (modo privado, disco lleno): la app sigue sin caché
    }
  }

  async set(key: string, value: unknown): Promise<void> {
    try {
      await this.db.cache.put({ key, value, savedAt: Date.now() });
    } catch {
      // Guardar es un extra: si falla, no se rompe nada
    }
  }

  async clear(): Promise<void> {
    try {
      await this.db.cache.clear();
    } catch {
      // nada que hacer
    }
  }
}