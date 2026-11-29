import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly username = signal('');
  readonly password = signal('');
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  async submit(): Promise<void> {
    if (this.loading()) return;

    this.loading.set(true);
    this.error.set(null);
    try {
      await this.auth.login(this.username().trim(), this.password());
      await this.router.navigate(['/dashboard']);
    } catch (e) {
      this.error.set(this.messageFor(e));
    } finally {
      this.loading.set(false);
    }
  }

  private messageFor(e: unknown): string {
    if (e instanceof HttpErrorResponse) {
      if (e.status === 401) return 'Usuario o contraseña incorrectos.';
      if (e.status === 0) return 'No se pudo conectar con el servidor.';
    }
    return 'Error inesperado. Intenta de nuevo.';
  }
}