import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_URL } from './config';
import { AlertItem, Device, Reading } from './models';

@Injectable({ providedIn: 'root' })
export class DevicesApi {
  private readonly http = inject(HttpClient);

  list(): Promise<Device[]> {
    return firstValueFrom(this.http.get<Device[]>(`${API_URL}/api/devices`));
  }

  history(deviceId: number, minutes = 60): Promise<Reading[]> {
    return firstValueFrom(
      this.http.get<Reading[]>(`${API_URL}/api/devices/${deviceId}/readings`, {
        params: { minutes },
      }),
    );
  }
  alerts(): Promise<AlertItem[]> {
  return firstValueFrom(this.http.get<AlertItem[]>(`${API_URL}/api/alerts`));
}
}