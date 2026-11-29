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