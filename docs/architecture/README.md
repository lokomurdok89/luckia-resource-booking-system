# Reservas · Guía de arquitectura

[Volver al README](../../README.md#arquitectura) · [Contrato](../contract.md) · [Matriz de pruebas](../cumplimiento.md)

[Dependencias](#dependencias) · [CQRS](#cqrs) · [Estados](#estados) · [RabbitMQ](#rabbitmq) · [Jaeger](#seguir-una-reserva-en-jaeger) · [Desarrollo local](#desarrollo-local) · [Entornos de prueba](#entornos-de-prueba) · [Diagramas](#diagramas-editables)

La [secuencia principal](../../README.md#qué-garantiza-una-confirmación) sigue una reserva desde el navegador hasta el Worker. Esta guía detalla las dependencias y explica cómo comprobar cada paso.

## Dependencias

Cada flecha indica una referencia directa `ProjectReference` desde el proyecto que la declara. Se omite el prefijo `Bookings.`. **No son llamadas en ejecución.**

[![Api referencia Infrastructure, que depende de Application y Contracts. Application referencia Domain y el Worker solo Contracts.](archify/dependencies.png)](archify/dependencies.png)

<details>
<summary>Ver diagrama Mermaid y fuente de Archify</summary>

```mermaid
flowchart TB
    Api --> Infrastructure
    Infrastructure --> Application
    Application --> Domain
    Infrastructure --> Contracts
    Worker["Notifications.Worker"] --> Contracts
```

[Diseño editable de Archify](archify/dependencies.json)

</details>

- [Api](../../src/Bookings.Api/Bookings.Api.csproj) registra las capas y usa tipos de Application y Domain disponibles de forma transitiva. [Infrastructure](../../src/Bookings.Infrastructure/Bookings.Infrastructure.csproj) implementa los puertos y materializa los contratos V1.
- [Application](../../src/Bookings.Application/Bookings.Application.csproj) solo referencia [Domain](../../src/Bookings.Domain/Bookings.Domain.csproj) entre los proyectos propios. El dominio no depende de EF, HTTP ni MediatR.
- [Worker](../../src/Bookings.Notifications.Worker/Bookings.Notifications.Worker.csproj) solo referencia [Contracts](../../src/Bookings.Contracts/Bookings.Contracts.csproj). Tiene su propia persistencia con Npgsql.
- [Bookings.Messaging](../../src/Bookings.Messaging/) es **código fuente enlazado**, no un séptimo proyecto. Infrastructure y Worker compilan la topología y las utilidades de trazas. API y Worker compilan el registro de telemetría.

[NetArchTest y las comprobaciones del proyecto](../../tests/Bookings.Architecture.Tests/HexagonalDependenciesTests.cs) verifican los límites permitidos. Una dependencia permitida no implica que exista una referencia directa.

## CQRS

El [controlador](../../src/Bookings.Api/Controllers/BookingsController.cs) adapta cada entrada a una petición de MediatR. Las flechas representan la ruta de ejecución, no las referencias anteriores.

[![El registro de tiempos y la validación preceden a cada handler. Las escrituras usan la unidad de trabajo y las consultas leen sin seguimiento.](archify/cqrs.png)](archify/cqrs.png)

<details>
<summary>Ver diagrama Mermaid y fuente de Archify</summary>

```mermaid
flowchart TB
    Send["ISender.Send"] --> Log["LoggingBehavior"]
    Log --> Val["ValidationBehavior"]
    Val -->|Comando| C["Crear · Confirmar · Cancelar"]
    Val -->|Consulta| Q["Listar · Obtener detalle"]
    C --> R["Repositorio y agregado"]
    R --> U["Unit of Work"]
    Q --> S["Read store sin tracking"]
    U --> DB[(PostgreSQL)]
    S --> DB
```

[Diseño editable de Archify](archify/cqrs.json)

</details>

**Entrada.** [LoggingBehavior](../../src/Bookings.Application/Behaviors/LoggingBehavior.cs) mide la duración incluso si hay error. [ValidationBehavior](../../src/Bookings.Application/Behaviors/ValidationBehavior.cs) ejecuta los validadores disponibles y acumula errores antes del handler. Hay validadores específicos de [alta](../../src/Bookings.Application/Features/Bookings/CreateBooking/CreateBookingValidator.cs) y [listado](../../src/Bookings.Application/Features/Bookings/GetBookings/GetBookingsValidator.cs). El agregado decide si admite una transición.

**Escritura.** El [repositorio](../../src/Bookings.Infrastructure/Persistence/Repositories/BookingRepository.cs) bloquea la fila al cargarla para cambiar su estado. Al confirmar, el handler comprueba la transición antes del solape. La [unidad de trabajo](../../src/Bookings.Infrastructure/Persistence/Services/BookingUnitOfWork.cs) toma el bloqueo de recurso y despacha los eventos al [handler de dominio](../../src/Bookings.Application/Features/Bookings/Events/BookingDomainEventHandler.cs). Este pasa datos al puerto; el [adaptador](../../src/Bookings.Infrastructure/Messaging/BookingEventOutbox.cs) serializa el V1 en el mismo contexto EF. Solo entonces se guarda y confirma la transacción.

**Lectura.** [BookingReadStore](../../src/Bookings.Infrastructure/Persistence/Repositories/BookingReadStore.cs) consulta la misma base. Para listar, filtra por recurso e intersección, cuenta y obtiene una página con orden por inicio e ID. Convierte la página materializada a DTO. No hay una segunda base ni sincronización de proyecciones.

## Estados

La reserva nace en `Pending`. Puede confirmarse o cancelarse. Una vez en `Confirmed`, solo admite la cancelación. `Cancelled` es un estado terminal.

[![De pendiente a confirmada si no hay solape. Se puede cancelar desde ambos estados.](archify/lifecycle.png)](archify/lifecycle.png)

<details>
<summary>Ver diagrama Mermaid y fuente de Archify</summary>

```mermaid
stateDiagram-v2
    [*] --> Pending : Crear
    Pending --> Confirmed : Confirmar sin solape
    Pending --> Cancelled : Cancelar
    Confirmed --> Cancelled : Cancelar
    Cancelled --> [*]
```

[Diseño editable de Archify](archify/lifecycle.json)

</details>

[Booking](../../src/Bookings.Domain/Entities/Booking.cs) exige un inicio futuro al crear. [DateRange](../../src/Bookings.Domain/ValueObjects/DateRange.cs) normaliza a UTC y microsegundos. Para el mismo recurso, hay intersección cuando `otro.inicio < fin` y `otro.fin > inicio`. La [Specification](../../src/Bookings.Domain/Specifications/ConfirmedOverlappingBookingSpec.cs) excluye el propio ID y solo considera otras confirmadas.

Un solape devuelve `409 booking.overlap` y deja la solicitud pendiente. Una transición inválida devuelve `422 booking.invalid_transition`. Ninguna genera un evento nuevo. `BookingCreated` es interno; confirmación y cancelación sí tienen contratos públicos.

## RabbitMQ

Las dos claves V1 comparten cola. La ruta a la DLQ nace de un **rechazo del consumidor sin reencolado**, no de una caída del broker.

[![El publicador envía a bookings.events. La cola de notificaciones entrega al Worker y deriva los rechazos sin reencolar a la DLQ.](archify/rabbitmq.png)](archify/rabbitmq.png)

<details>
<summary>Ver diagrama Mermaid y fuente de Archify</summary>

```mermaid
flowchart TB
    E["bookings.events · topic"]
    E -->|booking.confirmed.v1| Q["bookings.notifications"]
    E -->|booking.cancelled.v1| Q
    Q -->|Entrega| W["Worker"]
    Q -.->|Rechazo sin reencolar| D["bookings.dead · direct"]
    D -->|notification.failed| DLQ["bookings.notifications.dlq"]
```

[Diseño editable de Archify](archify/rabbitmq.json)

</details>

[El publicador y el consumidor declaran la misma topología](../../src/Bookings.Messaging/BookingTopology.cs). El primero usa mensajes persistentes, envío obligatorio y confirmaciones del broker. El segundo recibe un mensaje a la vez y envía ACK tras insertar o reconocer el duplicado.

| Situación | Qué queda pendiente |
| --- | --- |
| Broker no disponible o resultado ambiguo | Lo no confirmado sigue en la Outbox para otro lote. No se atribuye el fallo general a una reserva. |
| Publicación devuelta por falta de ruta | Se difieren los eventos de la reserva afectada durante 30 s. Reiniciar puede adelantar el reintento; no borra la fila. |
| JSON inválido o V1 incompleto | El Worker rechaza sin reintento. La cola principal lo deriva a la DLQ. |
| Error de persistencia reintentable | Tras agotar los intentos pasa a DLQ. `Notifications__MaxAttempts` admite de 1 a 10, con 3 por defecto. |

Una confirmación del broker no acredita el consumo. Tras confirmar o cancelar, consulta el log del Worker y abre una sesión de PostgreSQL desde Bash:

```sh
docker compose logs --tail 30 worker
docker compose exec postgres \
  psql -U bookings
```

En `psql`, consulta los eventos procesados. Sal con `\q`.

```sql
SELECT event_id, kind, correlation_id
FROM notifications.messages;
```

## Seguir una reserva en Jaeger

1. Confirma una reserva y abre [Jaeger](http://localhost:16686). Espera unos segundos si la traza aún no aparece.
2. Selecciona `bookings-api`, pulsa **Find Traces** y abre el POST de confirmación.
3. Busca el span productor `bookings.events publish` de `bookings-api` bajo el span HTTP. Su hijo `bookings.notifications process` pertenece a `bookings-worker`.

El [contexto W3C](../../src/Bookings.Messaging/BookingTracing.cs) se conserva en Outbox y pasa por cabeceras AMQP. Compose exporta por OTLP gRPC al puerto interno 4317. Jaeger almacena las trazas en memoria. El Trace ID enlaza spans, `X-Correlation-Id` permite buscar el flujo en los logs y `EventId` identifica el efecto que no debe repetirse.

## Desarrollo local

La [configuración de Compose](../../docker-compose.yml) permite cambiar `WEB_PORT`, `API_PORT`, `DB_PORT`, `AMQP_PORT`, `MANAGEMENT_PORT` y `JAEGER_PORT` en `.env`. Comprueba los puertos publicados con `docker compose ps`.

Para desarrollar Angular con la API ya levantada, instala dependencias con `npm --prefix web ci`, detén solo el servidor estático con `docker compose stop web` y ejecuta `npm --prefix web start`. La etiqueta `api-base` de [index.html](../../web/src/index.html) define la base de las solicitudes. Por defecto, `/api` se reenvía mediante [nginx](../../deploy/nginx.conf) o el [proxy de desarrollo](../../web/proxy.conf.mjs).

Angular no lee automáticamente el archivo de Compose. Si elegiste `WEB_PORT=4300` y `API_PORT=5088`, usa los mismos valores para que coincidan el origen de SignalR y la dirección del proxy. En PowerShell:

```powershell
$env:LUCKIA_API_PROXY_TARGET =
  'http://localhost:5088'
npm --prefix web start -- --port 4300
```

El [cliente SignalR](../../web/src/app/features/bookings/booking-updates.ts) recibe solo el ID. El listado repite la consulta activa y el detalle filtra por su ID. Al recuperar la conexión, ambas vistas consultan la API. Ante un fallo transitorio de lectura con datos previos, [el refresco](../../web/src/app/features/bookings/background-booking-refresh.ts) hace un único reintento automático. Si persiste el fallo, conserva datos y borradores y ofrece reintento manual sin repetir la escritura.

## Entornos de prueba

[Comandos de ejecución](../../README.md#pruebas). Para Karma configura `CHROME_BIN` si Chrome no está en su ubicación habitual. Para Playwright puedes usar `E2E_CHANNEL=chrome` en lugar de instalar Chromium.

| Proyecto Compose | Puertos del host | Ciclo de vida |
| --- | --- | --- |
| [luckia-tests](../../scripts/test.mjs) | 55433, 55673, 15673 | PostgreSQL y RabbitMQ para .NET. |
| [luckia-e2e](../../scripts/e2e.mjs) | 4210, 5090, 55435, 55675, 15675, 16687 | Espera salud, ejecuta Playwright, comprueba spans en Jaeger y detiene la pila. |
| [luckia-resilience](../../scripts/verify-messaging.mjs) | 5082, 55434, 55674, 15674 | Interrumpe sus propios servicios y verifica recuperación, duplicados y DLQ. No ejecutes dos copias simultáneas. |

Para detener los entornos que quedan activos sin borrar volúmenes:

```sh
docker compose -p luckia-tests stop
docker compose -p luckia-resilience stop
```

## Diagramas editables

Los seis [diseños de Archify](archify/) incluyen las referencias al código de `9f4ba51`. Las imágenes de 2400 px se capturaron con Playwright a partir de los HTML de Archify, con tipografía y colores ajustados para leerlas en GitHub. Pulsa una imagen para ampliarla. Cada desplegable conserva la vista Mermaid y enlaza su JSON editable.

En el [mapa de ejecución](../../README.md#servicios-en-ejecución), las flechas OTLP representan la exportación de trazas de la API y del Worker a Jaeger. Los dos bloques de PostgreSQL separan responsabilidades, no servidores. El publicador es un servicio en segundo plano de la API, no un contenedor adicional.

La secuencia de Archify muestra un orden posible tras el commit. Las ramas paralelas de Mermaid aclaran qué operaciones pueden adelantarse: la respuesta HTTP no espera al broker y el Worker puede recibir el evento antes del marcado de la Outbox.
