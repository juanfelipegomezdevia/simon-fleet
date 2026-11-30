# Simon Fleet

Sistema de monitoreo IoT para flotas vehiculares: ingesta de sensores, alerta predictiva de combustible (menos de 1 hora de autonomía), dashboard web en tiempo real y modo offline.

## Componentes

| Carpeta | Contenido |
|---|---|
| `backend/` | API en .NET 10 con SQLite, JWT manual, WebSocket nativo y pruebas unitarias (xUnit) |
| `web/` | Dashboard en Angular con MapLibre, Chart.js, IndexedDB y Service Worker |
| `simulator/` | Aplicación de consola que genera lecturas de 3 vehículos |

## Documentación

- [SETUP.md](SETUP.md): cómo correr el sistema en local
- [DESIGN.md](DESIGN.md): elección de stack y trade-offs técnicos

## Video

[Ver el video explicativo](https://youtu.be/6HHSdfaMEbo)

## Usuarios de prueba

| Usuario | Contraseña | Rol |
|---|---|---|
| `admin` | `Admin123!` | Admin |
| `user` | `User123!` | User |

## Inicio rápido

```
dotnet dev-certs https --trust
dotnet run --project backend/Fleet.Api --launch-profile https
dotnet run --project simulator/Fleet.Simulator
cd web && npm install && ng serve
```

Cada comando va en su propia terminal. El detalle completo está en [SETUP.md](SETUP.md).

## Pruebas

```
dotnet test backend
```
