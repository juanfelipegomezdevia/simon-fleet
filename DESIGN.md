# DESIGN.md — Simon Fleet

Sistema de monitoreo IoT para flotas vehiculares: ingesta de sensores, alerta predictiva de combustible, dashboard web en tiempo real y modo offline.

## 1. Arquitectura

```
Simulador ──POST /api/readings──► API (.NET 10) ──► SQLite
 (consola)                          │  validar → guardar → predecir → alerta
                                    │
                         WebSocket /ws (por rol)
                                    ▼
                          Angular (navegador)
                  mapa · gráficas · alertas · caché offline
```

| Proyecto | Responsabilidad |
|---|---|
| `backend/Fleet.Domain` | Lógica pura sin dependencias: JWT, hash de contraseñas, validador de lecturas, predictor de combustible, política de alertas, enmascarado. Se prueba sin base de datos. |
| `backend/Fleet.Infrastructure` | EF Core + SQLite, `FleetDbContext`, seed. |
| `backend/Fleet.Api` | Minimal APIs, autenticación, WebSocket (`RealtimeHub`). |
| `backend/Fleet.Tests` | Pruebas unitarias con xUnit. |
| `simulator/Fleet.Simulator` | Genera lecturas de 3 vehículos. |
| `web` | Angular (standalone, signals), MapLibre, Chart.js, Dexie, Service Worker. |

Regla de diseño: **la API decide, Angular solo muestra.** Autorización, enmascarado y filtrado de alertas ocurren en el servidor; ocultar elementos en la interfaz es solo comodidad.

## 2. Elección de stack y trade-offs

| Decisión | Por qué | Costo / alternativa |
|---|---|---|
| **.NET 10 Minimal APIs** | Menos ceremonia que controladores; el dominio vive en una librería aparte. | Sin atributos ni filtros de MVC. |
| **SQLite** | Cero instalación: el evaluador clona y corre. | Sin concurrencia de escritura alta. Migrar a PostgreSQL es cambiar el provider de EF Core. |
| **`EnsureCreated` en vez de migraciones** | Simple para una prueba técnica. | No evoluciona el esquema: al agregar tablas hay que borrar `fleet.db`. En producción se usarían migraciones. |
| **JWT HS256 manual** | Lo exige la prueba (sin librerías de validación). | Secreto compartido simétrico; no hay refresh tokens ni revocación. |
| **WebSocket nativo (no SignalR)** | Menos dependencias, fácil de consumir desde Angular y React Native. | La reconexión y el protocolo se implementan a mano. |
| **Angular + signals** | Estado reactivo simple y tipado. | Versión muy reciente; menos ejemplos disponibles. |
| **MapLibre + mosaicos de OpenStreetMap** | Sin clave de API. | Los mosaicos de OSM son para desarrollo; en producción se usaría un proveedor propio o de pago. |
| **Chart.js directo (sin wrapper)** | Los wrappers suelen ir atrás de las versiones nuevas de Angular. | Hay que crear y destruir el gráfico a mano. |
| **Dexie (IndexedDB)** | Almacenamiento asíncrono y grande para historial. | Dependencia extra frente a `localStorage`. |

## 3. Autenticación (JWT manual)

`JwtService` (en `Fleet.Domain/Auth`) usa solo la librería estándar:

- Firma **HMAC-SHA256** y codificación Base64Url.
- Al validar: exige exactamente 3 partes, **rechaza cualquier `alg` distinto de HS256** (incluido `none`), compara la firma con `CryptographicOperations.FixedTimeEquals` (evita timing attacks) y solo **después** de verificar la firma lee el payload.
- Valida emisor, rol y expiración. Recibe un `TimeProvider` para probar la expiración sin esperar.
- El secreto debe tener al menos 32 bytes.

Contraseñas: **PBKDF2-SHA256**, 100 000 iteraciones, salt aleatorio por usuario, formato `iteraciones.salt.hash`, comparación en tiempo constante.

Integración: un `AuthenticationHandler` propio lee `Authorization: Bearer`, delega en `JwtService` y construye el `ClaimsPrincipal`. La política `AdminOnly` exige el rol `Admin`. Sin token responde **401**; con token pero sin permiso, **403**.

**WebSocket:** el navegador no permite enviar el encabezado `Authorization` en un WebSocket, y poner el token en la URL lo dejaría en logs y proxies. Por eso el cliente envía `{"type":"auth","token":"..."}` como **primer mensaje**, con 5 s de plazo y 4 KB máximo. La conexión se cierra cuando vence el token.

## 4. Predicción de combustible

`FuelAutonomyPredictor` calcula `autonomía (h) = litros actuales / consumo (L/h)` y alerta si es **< 1 hora**.

- **Consumo por regresión lineal (mínimos cuadrados)** sobre las lecturas recientes, no "primera menos última": el sensor oscila y un solo valor ruidoso daría falsas alarmas.
- **Ventana de 30 minutos:** el consumo de hace una hora no representa el actual.
- **Detección de recarga:** si el nivel sube más de 3 L entre lecturas, se descartan las anteriores.
- **Datos insuficientes:** menos de 3 lecturas o menos de 30 s de diferencia → `InsufficientData`, sin alerta. No se inventan conclusiones.
- **Sin consumo** (< 0,1 L/h) → `NotConsuming`. Tanque en 0 → alerta inmediata.
- Los umbrales viven en `FuelPredictorOptions`, no como números mágicos.

**Ciclo de vida de la alerta** (`AlertPolicy`, lógica pura): una alerta está abierta mientras `ResolvedAt` es nulo. Se abre una sola vez al cruzar el umbral (no hay una alerta por lectura) y se cierra al recargar o cuando la autonomía vuelve a ser buena. `NotConsuming` no la cierra: un camión parado con el tanque casi vacío sigue sin combustible.

**Limitaciones:** asume consumo aproximadamente lineal en la ventana; no distingue ralentí de carga pesada, ni usa topografía o ruta. La detección de recarga por salto fijo (3 L) podría confundirse con ruido en tanques muy pequeños.

## 5. Privacidad

- El código real (`DEV-7F3A-XC54`) se enmascara en el **servidor** (`DeviceCodeMasker`) como `DEV-****-XC54` para usuarios no admin, en REST y en WebSocket. Si el formato es inesperado, se oculta por completo (falla hacia el lado seguro).
- Las URLs usan el `Id` numérico interno, nunca el código.
- La predicción y `hasActiveAlert` solo se envían a admins; `/api/alerts` devuelve 403 a un user y los mensajes `alert` del WebSocket no llegan a conexiones de rol User.
- El `RealtimeHub` serializa una vez por rol y cada conexión tiene una cola acotada (100 mensajes, descarta los más viejos), así un cliente lento no frena a los demás.

## 6. Estrategia offline

Tres capas:

1. **Datos (IndexedDB, Dexie):** dispositivos, historial del camión visto y alertas (solo admin). *Stale-while-revalidate*: se muestra lo guardado al instante y se pide lo fresco en paralelo; si el servidor no responde, se conserva lo guardado con un banner que indica la hora. Escritura limitada (cada ~5 s) para no saturar el disco. Lo guardado no se vuelve a guardar con una hora nueva si es dato viejo.
2. **Aplicación (Service Worker de Angular):** HTML, JS y CSS en caché, y los mosaicos del mapa ya vistos (máx. 500, 7 días). La API **no** se cachea en el worker: sus respuestas varían por rol.
3. **Conexión:** el WebSocket se reconecta con **backoff exponencial** (1 s → 30 s) con aleatoriedad, e inmediatamente al evento `online` del navegador. Al reconectar se recargan por REST dispositivos, historial y alertas, porque el WebSocket no reenvía lo perdido.

Seguridad de la caché: las claves incluyen el usuario y **todo se borra al cerrar sesión**.

**Limitaciones:** el login requiere servidor; si el token (1 h) vence sin conexión, no se puede volver a entrar. El Service Worker solo funciona en la build de producción. Los mosaicos solo están disponibles en las zonas ya visitadas.

## 7. Otros trade-offs conocidos

- **Token en `localStorage`:** necesario para el offline, pero legible por JavaScript (riesgo XSS). Se mitiga con expiración de 1 h y con el escapado por defecto de Angular. Alternativa: cookies `HttpOnly`, que complican el WebSocket y el móvil.
- **La ingesta usa una cuenta admin:** en producción cada dispositivo tendría su propia API key o certificado.
- **Guardar lectura y alerta no es una transacción única:** si el servidor cae entre ambos pasos, la alerta se recalcula con la siguiente lectura.
- **El hub vive en memoria:** con varias instancias de la API cada una solo conoce sus conexiones; para escalar haría falta un bus (por ejemplo Redis pub/sub).
- **CORS** limitado al origen configurado en `Cors:Origins`, sin credenciales.

## 8. Pruebas

Pruebas unitarias (xUnit) sobre la lógica crítica: JWT (válido, expirado, firma alterada, `alg: none`, mal formado), hash de contraseñas, validador de lecturas, predictor (consumo estable, ruido, recarga, datos insuficientes, tanque vacío, orden, ventana), política de alertas y enmascarado.

## 9. Pendiente / con más tiempo

- **App móvil (React Native): no implementada.** Se priorizó web, backend, offline y documentación. Para el móvil harían falta además el registro de tokens de Expo y el envío de notificaciones push desde la API.
- Migraciones de EF Core y PostgreSQL.
- Pruebas de integración de la API y del frontend.
- API key por dispositivo, refresh tokens y revocación.
- Bus de mensajes para escalar el WebSocket.
