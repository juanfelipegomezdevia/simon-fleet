# SETUP.md — Simon Fleet

Guía para correr el sistema en local: API, simulador y dashboard web.

## Requisitos

| Herramienta | Versión |
|---|---|
| .NET SDK | 10 |
| Node.js | 22 o superior (probado con 24) |
| Angular CLI | 22 (`npm i -g @angular/cli`) |
| Git | cualquiera reciente |

No hace falta instalar base de datos: se usa SQLite (archivo `fleet.db`, se crea solo).

> **Importante:** no clones el repositorio en una ruta que contenga `#` (por ejemplo `C:\Users\yo\C#\proyecto`). El servidor de desarrollo de Angular (Vite) corta la ruta en ese carácter y la página queda en blanco. Evita también rutas con espacios o tildes.

## 1. Clonar

```
git clone <URL_DEL_REPO> simon-fleet
cd simon-fleet
```

## 2. Certificado HTTPS de desarrollo (una sola vez)

La API usa `https://localhost:7212`. Para que el navegador y el simulador confíen en el certificado:

```
dotnet dev-certs https --trust
```

Acepta el aviso que aparece.

## 3. Backend (API)

```
dotnet run --project backend/Fleet.Api --launch-profile https
```

- Escucha en `https://localhost:7212` (y `http://localhost:5273`).
- Al arrancar crea `fleet.db` y siembra usuarios y dispositivos.
- Para reiniciar los datos: detén la API y borra `fleet.db`, `fleet.db-wal` y `fleet.db-shm` (carpeta de `Fleet.Api`).

También puedes abrir `backend/Fleet.slnx` en Visual Studio 2026 y ejecutar `Fleet.Api` con F5.

### Usuarios de prueba

| Usuario | Contraseña | Rol |
|---|---|---|
| `admin` | `Admin123!` | Admin |
| `user` | `User123!` | User |

### Dispositivos sembrados

`DEV-7F3A-XC54` (Camión 01), `DEV-91BC-QW21` (Camión 02), `DEV-4D2E-LK88` (Furgón 03).

### Configuración

`backend/Fleet.Api/appsettings.json`:

| Clave | Uso |
|---|---|
| `ConnectionStrings:Default` | Base SQLite (`Data Source=fleet.db`) |
| `Jwt:Secret` | Secreto de firma (mínimo 32 bytes). **El valor del repo es solo de desarrollo.** |
| `Jwt:Issuer`, `Jwt:LifetimeMinutes` | Emisor y duración del token (60 min) |
| `Cors:Origins` | Orígenes permitidos (`http://localhost:4200`) |

En un despliegue real el secreto se sobrescribe con la variable de entorno `Jwt__Secret`.

## 4. Simulador de sensores

En otra terminal, con la API corriendo:

```
dotnet run --project simulator/Fleet.Simulator
```

Envía una lectura por vehículo cada 3 s. Los consumos están exagerados a propósito para ver alertas en minutos:

| Vehículo | Comportamiento |
|---|---|
| `DEV-91BC-QW21` | Alerta a los ~30 s |
| `DEV-7F3A-XC54` | Alerta a los ~3 min |
| `DEV-4D2E-LK88` | Sano, nunca alerta |

Presiona **R** para recargar combustible en todos (cierra las alertas abiertas). `Ctrl+C` para salir.

## 5. Frontend web (desarrollo)

```
cd web
npm install
ng serve
```

Abre `http://localhost:4200` e inicia sesión. Debe haber API y simulador corriendo para ver datos.

Las URLs de la API están en `web/src/app/core/config.ts`.

## 6. Frontend web (producción, con modo offline)

El Service Worker solo está activo en la build de producción:

```
cd web
npm run build
npx serve -s dist/web/browser -l 4200
```

Usa el puerto **4200**: el CORS de la API solo permite ese origen.

Prueba del offline: abre la app, mueve el mapa y selecciona un camión, espera ~10 s, detén `serve` y la API, y recarga (F5). La app debe abrir con los datos guardados y un banner amarillo.

Si ves código viejo tras recompilar, recarga dos veces o usa DevTools → Application → Service Workers → *Update on reload*. Si vuelves a `ng serve` y algo se comporta raro, pulsa *Unregister* en esa misma pestaña.

## 7. Pruebas

```
dotnet test backend
```

Ejecuta las pruebas unitarias del backend (JWT, contraseñas, validador de lecturas, predictor de combustible, política de alertas y enmascarado). Filtro opcional:

```
dotnet test backend --filter "FullyQualifiedName~FuelAutonomyPredictorTests"
```

## 8. Qué probar a mano

| Prueba | Resultado esperado |
|---|---|
| Entrar como `admin` | Códigos reales, autonomía, botón **Alertas** |
| Entrar como `user` | Códigos `DEV-****-XC54`, sin autonomía ni alertas |
| `GET /api/alerts` con token de user | `403` |
| Presionar **R** en el simulador | Las alertas pasan a cerradas |
| Detener la API con el dashboard abierto | "Sin conexión" y reconexión automática al volver |

## Solución de problemas

| Síntoma | Causa probable |
|---|---|
| `no such table: ...` | `fleet.db` es de una versión anterior: bórrala (ver sección 3) |
| Login: "No se pudo conectar con el servidor" | API apagada, certificado sin confiar o error de CORS |
| Página en blanco con `ng serve` | Ruta del repo con `#` |
| El simulador no arranca | La API no está corriendo en `https://localhost:7212` |
| WebSocket se cierra con 1008 | Token vencido (1 h): vuelve a iniciar sesión |
