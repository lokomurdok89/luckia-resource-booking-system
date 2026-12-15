# Reservas de recursos

Se puede pedir el mismo horario varias veces; solo una solicitud puede **confirmarse**. El resto sigue pendiente. La decisión es síncrona en PostgreSQL. Notificarla es asíncrono: un fallo de RabbitMQ no impide reservar.

## Arranque local

Desde la raíz, con Docker Compose v2 o superior (contenedores Linux) y Node 24 LTS:

```sh
node scripts/init.mjs
docker compose up -d --build --wait
```

El primer comando crea claves locales aleatorias en `.env` solo si no existe. No publiques ese archivo ni lo regeneres con volúmenes existentes. El segundo construye API y Worker con el SDK 8, compila Angular y sirve la SPA con nginx. La primera ejecución necesita acceso a los registros de imágenes, NuGet y npm. Espera a que [health](http://localhost:5080/health) indique PostgreSQL y RabbitMQ saludables: los contenedores pueden estar en ejecución antes de terminar las migraciones.

- [Reservas](http://localhost:4200/bookings) · [Swagger](http://localhost:5080/swagger) · [RabbitMQ](http://localhost:15672) (usuario `bookings`, clave local `RABBITMQ_PASSWORD`).
- Puertos locales configurables en `.env`: WEB_PORT=4200, API_PORT=5080, DB_PORT=55432, AMQP_PORT=55672, MANAGEMENT_PORT=15672. Los scripts de pruebas reservan otros puertos.
- `docker compose ps` muestra el estado. Para parar sin eliminar datos: `docker compose stop`. Para volver: `docker compose up -d`.

**Prueba rápida.** La primera inicialización inserta tres ejemplos de Room-A para el día siguiente al arranque, en UTC. La interfaz los convierte a hora local. A las 10:00–11:00 ya hay una confirmación; intenta confirmar la fila de las 10:30 y verás un conflicto sin cambio de estado. La de las 11:00–12:00 sí se puede confirmar. Cancélala con motivo. Los ejemplos tienen identificadores fijos: no se duplican ni se reinician al arrancar de nuevo. La semilla no genera avisos históricos.

```sh
docker compose logs --tail 30 worker
docker compose exec postgres psql -U bookings -c "SELECT event_id, correlation_id FROM notifications.messages"
```

## Validación y desarrollo

Para las pruebas en el host: SDK .NET 8, Node 24, Chrome y Docker en marcha. Ejecuta primero `node scripts/init.mjs`. No se necesita un servicio cloud ni una cuenta.

```sh
dotnet build Bookings.sln
node scripts/test.mjs
npm --prefix web ci
npm --prefix web run build
npm --prefix web test
node scripts/verify-messaging.mjs
```

- `scripts/test.mjs` levanta PostgreSQL y RabbitMQ en **luckia-tests** (55433, 55673, 15673) y llama a `dotnet test Bookings.sln` con las conexiones de prueba. En `tests/` hay pruebas de dominio con reloj controlado, aplicación y WebApplicationFactory. Esta última debe observar el mensaje en el broker, no solo el registro en la base de datos. Para ejecutar solo una suite sin Docker: `dotnet test tests/Bookings.Domain.Tests` o `dotnet test tests/Bookings.Application.Tests`.
- Karma + TestBed usan ChromeHeadless sin watch. Si Chrome no está en la ubicación habitual, define CHROME_BIN. Para desarrollo, con la API levantada, detén solo el frontal con `docker compose stop web` y usa `npm --prefix web start`. La etiqueta `api-base` de `web/src/index.html` selecciona la base; por defecto `/api` va al proxy de nginx o, en desarrollo, a LUCKIA_API_PROXY_TARGET (por defecto http://localhost:5080).
- `scripts/verify-messaging.mjs` construye **luckia-resilience** (5082, 55434, 55674, 15674). Detiene **su propio broker**, comprueba el 200 y el pendiente, lo restaura y espera la notificación. Reenvía el mismo evento, verifica el descarte y una única fila; envía JSON inválido y un evento incompleto a la DLQ. Finalmente detiene su propio PostgreSQL, comprueba los tres intentos de persistencia y el envío a DLQ, y restaura la base de datos. Usa datos sintéticos y esperas acotadas. No ejecutes dos copias en paralelo.
- Puedes parar los entornos de prueba sin perder datos con `docker compose -p luckia-tests stop` y `docker compose -p luckia-resilience stop`.

## Arquitectura

Las flechas entre proyectos indican dependencias directas o transitivas; las discontinuas, tráfico en ejecución. En `src/` los nombres llevan el prefijo `Bookings.`. El [contrato HTTP y de eventos](docs/contract.md) documenta las cinco operaciones, respuestas, errores, fechas y orden.

```mermaid
flowchart LR
  Web["web / Angular"] -. HTTP .-> Api
  Api --> Infrastructure
  Api --> Application
  Infrastructure --> Application
  Application --> Domain
  Infrastructure --> Contracts
  Worker["Notifications.Worker"] --> Contracts
  Infrastructure -. EF Core .-> PG[(PostgreSQL)]
  Infrastructure -. Outbox .-> MQ[RabbitMQ]
  MQ -. AMQP .-> Worker
  Worker -. Npgsql .-> PG
```

**Dónde hacer un cambio:**

- **HTTP:** `Bookings.Api` compone el host y adapta las peticiones. El controlador delega en el mediador. Los modelos de salida son los de Application: no hay una segunda copia para HTTP.
- **Casos de uso:** en `Bookings.Application/Features/Bookings` cada operación reúne su comando o consulta, handler y validación cuando procede. Los puertos se definen en `Abstractions` y los comportamientos transversales en `Behaviors`.
- **Reglas:** `Bookings.Domain` contiene el agregado, los objetos de valor, los eventos internos y la Specification. No depende de HTTP, EF ni MediatR.
- **Datos:** `Bookings.Infrastructure/Persistence` implementa los puertos. El repositorio trabaja con el agregado, sin exponer IQueryable. Las lecturas filtran en SQL sin tracking, con desempate por ID y paginación antes de materializar.
- **Mensajería:** `Bookings.Contracts` publica los eventos V1 y claves de enrutamiento. Infrastructure y el Worker compilan el mismo archivo de topología de `src/Bookings.Messaging` mediante un enlace de MSBuild. No es otro proyecto ni obliga al Worker a referenciar Infrastructure.
- **SPA:** en `web/src/app`, `features/bookings` contiene las vistas, modelos y cliente de reservas; `core` configura el transporte y normaliza errores HTTP; `shared` contiene la tabla genérica. Los parámetros de URL gobiernan el listado.

**Compatibilidad de EF:** el historial de migraciones y el snapshot conservan sus nombres y contenido originales. Los namespaces de `Booking`, `BookingsDbContext` y `OutboxMessage` mantienen las identidades usadas por EF aunque cambie su ubicación física.

```mermaid
sequenceDiagram
  participant API
  participant App as Application
  participant B as Booking
  participant DB as PostgreSQL
  participant P as OutboxPublisher
  participant MQ as RabbitMQ
  participant W as Worker
  API->>App: ConfirmBookingCommand + contexto de correlación
  App->>DB: Cargar con bloqueo y comprobar solape
  App->>B: Confirm(hasOverlap, clock)
  B-->>App: BookingConfirmed interno
  App->>App: UoW despacha al handler de dominio
  App->>DB: Commit único de reserva y BookingConfirmedV1
  App-->>API: 200 Confirmed
  P->>DB: Leer pendientes
  P->>MQ: Publicar mensaje persistente
  MQ-->>P: Publisher confirm
  P->>DB: Marcar procesado
  MQ->>W: Entregar
  W->>DB: Insertar por EventId si no existe
  W-->>MQ: ACK tras persistir
```

La cancelación sigue el mismo flujo con `BookingCancelledV1` y `reason`. `BookingCreated` es solo interno. El handler en Application extrae los datos, incluido el identificador de correlación, para un puerto tipado; el adaptador de Infrastructure construye el contrato V1 en el mismo DbContext. Así Application no importa Contracts. El Worker solo referencia Contracts y gestiona su propio esquema.

**Topología durable.** Exchange topic `bookings.events` → bindings `booking.confirmed.v1` y `booking.cancelled.v1` → cola `bookings.notifications`. Fallos persistentes → exchange directo `bookings.dead` → clave `notification.failed` → `bookings.notifications.dlq`. La Outbox consulta hasta 20 pendientes por segundo y reintenta los no confirmados. El Worker rechaza mensajes malformados directamente; ante fallos de persistencia hace tres intentos por defecto (Notifications__MaxAttempts, de 1 a 10), con esperas de 250 y 500 ms. El publicador declara la topología antes de publicar, incluso si el consumidor no ha arrancado. Usa `X-Correlation-Id` para seguir un comando en los logs y la notificación; no es la clave de deduplicación.

## Cinco decisiones

### 1. Validar sin confiar en la interfaz

**Contexto:** un cliente puede llamar directamente a la API. **Decisión:** formularios tipados para respuesta inmediata, parser HTTP para fechas con zona, FluentValidation en el pipeline para acumular errores por campo y VO/agregado como última barrera. Excepciones tipadas para invariantes: cortan el comando y se traducen una vez a ProblemDetails. **Alternativas:** solo validar en el controlador o propagar Result en cada firma. **Consecuencia:** se repiten algunas comprobaciones de UX, pero el dominio se protege incluso sin HTTP.

### 2. Mediador

**Contexto:** cinco casos de uso requieren validación y registro comunes. **Decisión:** MediatR 12, un handler por operación y behaviors de logging y validación. **Alternativas:** dispatcher propio o generador. **Consecuencia:** dependencia y despacho indirecto a cambio de no mantener un pipeline casero. No hay bus distribuido para comandos locales.

### 3. Dos tipos de carrera

**Contexto:** dos solicitudes pueden ver un intervalo libre simultáneamente. **Decisión:** intervalos semiabiertos y Specification con inicio menor que el fin ajeno y fin mayor que su inicio. El bloqueo FOR UPDATE serializa cambios del mismo ID. Entre IDs distintos, un bloqueo transaccional por hash de recurso justo antes de escribir la confirmación evita el interbloqueo entre inserciones simultáneas en el índice. GiST con btree_gist excluye rangos solapados del mismo recurso solo si están confirmados. **Alternativas:** serializable con reintentos o un bloqueo global; una versión por fila no protege filas distintas. **Consecuencia:** dependencia de PostgreSQL y permiso para crear la extensión. Una colisión de hash solo serializa recursos adicionales. Solo 23P01 de la restricción concreta se traduce a 409. Una transición inválida tiene prioridad y devuelve 422.

### 4. Entrega al menos una vez

**Contexto:** una caída entre guardar y publicar perdería el aviso. **Decisión:** guardar evento y agregado juntos, publicar pendientes en segundo plano y marcar solo después de la confirmación del broker. El Worker usa EventId único, no BookingId: una reserva puede generar dos avisos legítimos. **Alternativas:** publicación directa o una biblioteca de Outbox. **Consecuencia:** consistencia eventual; un fallo después de publicar puede repetir el mensaje, no la fila.

### 5. Tabla genérica en Angular

**Contexto:** la variante se dejó abierta. **Decisión:** Angular standalone, por experiencia del equipo, formularios reactivos tipados y templates proyectados. GenericTable recibe datos y clave de fila, renderiza cabecera y celdas, y emite el elemento por clic o Enter. El consumidor conoce las reservas y navega. **Alternativas:** React o una tabla específica. **Consecuencia:** algo más de marcado y pruebas propias a cambio de mantener el componente independiente del dominio, sin librería global de estado.

## Límites y uso de IA

Entorno de evaluación local, sin autenticación ni envío real de correo. Usa datos ficticios. Una instancia de API/publicador y un Worker; no se garantiza orden global. Los volúmenes y mensajes procesados se conservan. Para un despliegue real habría que separar usuarios y permisos de base de datos, limitar retención y proteger los datos de cliente.

Se usó OpenAI Codex con agentes especializados para analizar el enunciado, proponer el contrato, implementar .NET y Angular, diseñar la interfaz, preparar pruebas y revisar cambios. Las comprobaciones ejecutables usan xUnit, Karma, Docker y el navegador; no se toma la respuesta del modelo como resultado de una prueba.

## Qué haría con más tiempo

Automatizaría el recorrido de navegador en CI, añadiría métricas de antigüedad de Outbox y alertas de DLQ, y probaría reenvío controlado y coordinación entre múltiples publicadores antes de escalar.
