# Luckia · Reservas de recursos

¿Qué ocurre si dos equipos intentan confirmar la misma sala para horarios que se solapan? **Solo una reserva se confirma.** La otra sigue pendiente y ambas ventanas se actualizan sin recargar.

[![Ver el resumen de Luckia en 1 minuto y 15 segundos](docs/demo/portada-resumen.png)](docs/demo/luckia-resumen.mp4)

**[Ver resumen · 1:15](docs/demo/luckia-resumen.mp4)** · [Demostración completa · 6:20](docs/demo/luckia-demo.mp4) · [Matriz de cumplimiento](docs/cumplimiento.md)

El resumen muestra cuándo se rechaza un solape, cómo se actualizan dos ventanas con SignalR y por qué se puede confirmar una reserva aunque RabbitMQ esté caído.

<details>
<summary>Capítulos de la demostración completa</summary>

| Tiempo | Recorrido | Tiempo | Verificación técnica |
| --- | --- | --- | --- |
| 00:06 | Arquitectura y estructura | 03:19 | PostgreSQL y RabbitMQ Management |
| 00:28 | Alta, validación, confirmación, cancelación y 422 | 03:47 | Caída del broker, recuperación y reentrega |
| 01:38 | Filtros, orden, paginación y teclado | 04:31 | Traza completa en Jaeger |
| 02:18 | Solape y adyacencia | 04:52 | Dos confirmaciones simultáneas |
| 02:45 | SignalR en dos ventanas | 05:11 | Tests, definición de CI y Playwright |

</details>

Ambos vídeos son MP4 a 1080p con texto en pantalla, sin audio. Usan datos ficticios y horarios UTC. Si el visor no reproduce el MP4, descárgalo y ábrelo localmente.

[Arranque](#arranque) · [Recorrido](#recorrido) · [Arquitectura](#arquitectura) · [Mensajería](#mensajería) · [Pruebas](#pruebas) · [Decisiones](#decisiones)

## Arranque

Desde la raíz del repositorio, con **Docker Compose v2** (contenedores Linux) y **Node.js 24 LTS**:

```sh
node scripts/init.mjs
docker compose up -d --build --wait
```

El primer comando crea las claves locales en `.env` si ese archivo no existe. No lo publiques ni lo regeneres si conservas los volúmenes. Compose compila la API y el Worker con el SDK .NET 8, compila Angular y sirve la SPA con nginx. La primera compilación descarga imágenes y paquetes de NuGet y npm. Antes de abrir la aplicación, comprueba que [health](http://localhost:5080/health) indique que PostgreSQL y RabbitMQ están disponibles: los contenedores pueden arrancar antes de que terminen las migraciones.

| Servicio | Acceso local |
| --- | --- |
| Aplicación | [Reservas](http://localhost:4200/bookings) |
| API | [Swagger](http://localhost:5080/swagger) · [health](http://localhost:5080/health) |
| RabbitMQ | [Consola de administración](http://localhost:15672). Usuario local `bookings`; contraseña generada en `RABBITMQ_PASSWORD`. |
| Jaeger | [Trazas](http://localhost:16686). Almacenamiento en memoria. |

Si hay conflictos, ajusta `WEB_PORT`, `API_PORT`, `DB_PORT`, `AMQP_PORT`, `MANAGEMENT_PORT` o `JAEGER_PORT` en `.env`. Consulta `docker compose ps`. Para detener y reanudar sin borrar los volúmenes usa `docker compose stop` y `docker compose up -d`.

## Recorrido

En la primera inicialización de la base de datos aparecen tres reservas sintéticas para `Room-A`, fechadas al día siguiente en UTC. El listado muestra las horas locales del navegador.

| Horario UTC | Estado inicial | Qué comprobar |
| --- | --- | --- |
| 10:00–11:00 | Confirmada | Es la reserva que protege el intervalo. |
| 10:30–11:30 | Pendiente | Al confirmar, la API devuelve `409 booking.overlap`. El detalle muestra el conflicto y conserva el estado **Pendiente**. |
| 11:00–12:00 | Pendiente | Puede confirmarse: empieza justo al terminar la primera. |

1. Filtra por `Room-A` y recarga el listado. El filtro se conserva en la URL. Abre cualquier fila con clic o **Enter**.
2. Reproduce el conflicto y la adyacencia de la tabla. Después cancela la reserva de las 11:00 con un motivo opcional desde el detalle.
3. Usa **Nueva reserva** para registrar una solicitud futura. Aparece como pendiente; el formulario muestra los errores junto a sus campos.

La semilla tiene identificadores fijos: reiniciar los contenedores no duplica ni devuelve los ejemplos a su estado inicial. Tampoco genera notificaciones por la reserva ya confirmada en la semilla.

**Prueba en dos ventanas.** Abre el listado en una y una reserva pendiente en la otra. Confirma la reserva sin solapes: la fila cambia sin recargar. Abre el mismo detalle en ambas y cancela desde la segunda. SignalR envía solo el ID tras el commit. Las vistas consultan de nuevo la API al recibir el aviso o al reconectar. La notificación en vivo es de mejor esfuerzo, independiente de la entrega durable de RabbitMQ.

Si una lectura en segundo plano falla por un problema transitorio, la vista la reintenta una vez. Si no se recupera, conserva los datos y los borradores, indica que la información puede estar desactualizada y ofrece **Reintentar actualización**. El reintento nunca repite una confirmación ni una cancelación.

## Arquitectura

La API sigue una **arquitectura hexagonal**: HTTP es el adaptador de entrada y Application define los puertos que implementa Infrastructure para persistencia y mensajería. El [contrato HTTP y de eventos](docs/contract.md) describe las cinco operaciones, los errores y el formato de fechas.

- **DDD.** El agregado `Booking` decide si una reserva puede cambiar de estado. La regla de solape permite que una reserva termine justo cuando empieza otra. El dominio no necesita conocer PostgreSQL ni RabbitMQ.
- **CQRS.** [ConfirmBookingHandler](src/Bookings.Application/Features/Bookings/ConfirmBooking/ConfirmBookingHandler.cs) carga el agregado y coordina la escritura. [GetBookingsHandler](src/Bookings.Application/Features/Bookings/GetBookings/GetBookingsHandler.cs) usa un lector sin seguimiento que pagina en SQL y convierte el resultado a DTO. Ambos usan la misma base de datos.

Las flechas continuas representan referencias directas entre proyectos `.NET`; las discontinuas, comunicación en ejecución.

```mermaid
flowchart LR
  Web["Angular"] -. HTTP .-> Api["API .NET 8"]
  Api -. SignalR .-> Web
  Api --> Infra["Infrastructure"]
  Infra --> App["Application"]
  App --> Domain["Domain"]
  Infra --> Contracts["Contracts V1"]
  Worker["Notifications.Worker"] --> Contracts
  Infra -. EF Core .-> DB[(PostgreSQL)]
  Infra -. Publicación .-> Broker[RabbitMQ]
  Broker -. Entrega .-> Worker
  Worker -. Npgsql .-> DB
  Api -. OTLP .-> Jaeger["Jaeger"]
  Worker -. OTLP .-> Jaeger
```

| Dónde | Responsabilidad |
| --- | --- |
| `src/Bookings.Api` | Adapta HTTP y registra dependencias. El controlador envía comandos y consultas al mediador; las respuestas usan los DTO de Application. |
| `src/Bookings.Application` | MediatR despacha cada operación a su handler. Los behaviors aplican validación y registro. Las consultas devuelven DTO, no agregados. |
| `src/Bookings.Domain` | `Booking`, objetos de valor, eventos internos y Specification de solape, sin dependencias de EF, HTTP ni MediatR. |
| `src/Bookings.Infrastructure` | Repositorio y Unit of Work sobre EF Core. El repositorio no expone `IQueryable`. Las lecturas filtran y paginan en SQL, sin tracking y con desempate por ID. |
| `src/Bookings.Contracts` y `src/Bookings.Notifications.Worker` | Contratos RabbitMQ versionados y consumidor independiente con su propio esquema en PostgreSQL. Worker solo referencia Contracts. |
| `web/src/app` | Angular standalone con TypeScript estricto. `features/bookings` reúne vistas, modelos y cliente; `core` configura HTTP y normaliza errores; `shared/generic-table` no conoce el dominio. |
| `tests/` y `scripts/` | Suites de .NET y automatización del arranque y las pruebas. Las pruebas de Angular viven junto a su código en `web/`. |

Los adaptadores comparten archivos de topología e instrumentación de `src/Bookings.Messaging` mediante enlaces de compilación, sin añadir referencias entre proyectos.

## Mensajería

Al confirmar, el Unit of Work entrega `BookingConfirmed` al handler de dominio. Este extrae los datos y llama al puerto de salida; Infrastructure construye `BookingConfirmedV1` y lo guarda en la Outbox en la **misma transacción** que la reserva. La cancelación sigue el mismo flujo con `BookingCancelledV1` y `reason`. `BookingCreated` es interno.

```mermaid
sequenceDiagram
  actor Client as Cliente
  participant API
  participant App as Application
  participant Booking
  participant Infra as Infrastructure / Unit of Work
  participant DB as PostgreSQL
  participant Publisher as OutboxPublisher
  participant MQ as RabbitMQ
  participant Worker
  Client->>API: POST /api/bookings/{id}/confirm
  API->>App: ConfirmBookingCommand + contexto de correlación
  App->>Infra: Cargar con bloqueo y consultar solape
  Infra->>DB: Leer y comprobar en SQL
  App->>Booking: Confirm
  Note over App,Booking: El agregado registra BookingConfirmed
  App->>Infra: SaveChangesAsync
  Infra->>App: Despachar evento de dominio
  App->>Infra: Pasar los datos al puerto de Outbox
  Infra->>DB: Commit conjunto de reserva y Outbox con contexto W3C
  App-->>API: DTO Confirmed
  API--)Client: SignalR BookingChanged(id) a las vistas conectadas
  API-->>Client: 200 Confirmed
  Publisher->>DB: Leer pendientes
  Publisher->>MQ: Mensaje persistente + cabeceras de traza
  par Confirmación al publicador
    MQ-->>Publisher: Publisher confirm
    Publisher->>DB: Marcar procesado
  and Entrega al consumidor
    MQ->>Worker: Entregar evento y contexto
    Worker->>DB: Insertar si EventId no existe
    Worker-->>MQ: ACK
  end
```

| Paso | Topología durable |
| --- | --- |
| Publicación | Exchange topic `bookings.events`, claves `booking.confirmed.v1` y `booking.cancelled.v1`. |
| Consumo | Cola `bookings.notifications`, enlazada a ambas claves. |
| Fallo persistente | Exchange directo `bookings.dead`, clave `notification.failed`, cola `bookings.notifications.dlq`. |

El publicador declara la topología antes de enviar, incluso si el Worker todavía no arrancó. Consulta lotes de hasta 20 registros cada segundo y reintenta los que sigan pendientes. Si RabbitMQ devuelve un evento sin ruta, el publicador aplaza 30 segundos los eventos de esa reserva y sigue con las demás. El plazo se guarda en memoria: un reinicio puede adelantar el reintento, pero el evento permanece en PostgreSQL hasta que el broker confirme la publicación.

El Worker rechaza mensajes inválidos; ante un fallo de persistencia hace tres intentos por defecto (esperas de 250 y 500 ms) antes de enviar a la DLQ. `Notifications__MaxAttempts` admite de 1 a 10 intentos. `X-Correlation-Id` permite seguir la operación en los eventos y logs; **`EventId`** es la clave que evita avisos duplicados.

Tras confirmar o cancelar una reserva, puedes comprobar el resultado sin enviar ningún correo:

```sh
docker compose logs --tail 30 worker
docker compose exec postgres psql -U bookings -c "SELECT event_id, kind, correlation_id FROM notifications.messages"
```

**OpenTelemetry.** Tras confirmar o cancelar, abre [Jaeger](http://localhost:16686), selecciona `bookings-api` y pulsa **Find Traces**. Abre el POST correspondiente y comprueba la cadena HTTP → `bookings.events publish` → `bookings.notifications process` en `bookings-worker`. La exportación puede tardar unos segundos. La Outbox conserva el contexto W3C; el mensaje lo continúa en cabeceras AMQP sin modificar el JSON V1. El mismo Trace ID enlaza ambos procesos. Compose exporta por OTLP gRPC al puerto interno 4317 de [Jaeger](https://www.jaegertracing.io/docs/2.23/getting-started/).

## Pruebas

**60 pruebas superadas:** 38 de .NET (11 dominio, 5 aplicación, 6 arquitectura, 16 integración), 18 de Angular y 4 de Playwright. Los vídeos reflejan la ejecución anterior a las dos nuevas pruebas. Además se comprobaron las trazas y la recuperación ante fallos. [NetArchTest](tests/Bookings.Architecture.Tests/HexagonalDependenciesTests.cs) comprueba dependencias compiladas; la suite revisa también las referencias declaradas. La prueba de [concurrencia](tests/Bookings.Api.IntegrationTests/Persistence/BookingConcurrencyTests.cs) sincroniza dos confirmaciones: una obtiene `200` y genera un evento; la otra recibe `409` y sigue pendiente sin eventos.

Para repetirlas necesitas el SDK **.NET 8**, Node.js 24, Chrome y Docker. Ejecuta primero `node scripts/init.mjs` desde la raíz.

```sh
dotnet build Bookings.sln -c Release
node scripts/test.mjs -c Release --no-build
npm --prefix web ci
npm --prefix web run build
npm --prefix web test
cd web
npx playwright install chromium
cd ..
node scripts/e2e.mjs
node scripts/verify-messaging.mjs
```

- **.NET.** `scripts/test.mjs` ejecuta `dotnet test Bookings.sln` con PostgreSQL y RabbitMQ reales en el proyecto Compose `luckia-tests` (55433, 55673, 15673). Incluye reglas de dominio con reloj controlado, validación de aplicación, HTTP y concurrencia. La prueba con `WebApplicationFactory` observa la publicación en el broker, no solo la fila de Outbox. Sin Docker puedes ejecutar `dotnet test tests/Bookings.Domain.Tests` y `dotnet test tests/Bookings.Application.Tests`.
- **Angular.** Karma y TestBed usan ChromeHeadless sin watch. Define `CHROME_BIN` si Chrome no está en su ubicación habitual.
- **Playwright y trazas.** `scripts/e2e.mjs` crea o reutiliza `luckia-e2e` (4210, 5090, 55435, 55675, 15675, 16687), espera la API, ejecuta el navegador, verifica en Jaeger los spans y sus padres y detiene esa pila. Si ya tienes Chrome, puedes omitir la instalación de Chromium definiendo `E2E_CHANNEL=chrome`. El [workflow](.github/workflows/ci.yml) instala Chromium con las dependencias de Linux y ejecuta las suites en push, pull request o despacho manual. Validado localmente; no se ha ejecutado en GitHub.
- **Resiliencia.** `scripts/verify-messaging.mjs` usa el proyecto aislado `luckia-resilience` (5082, 55434, 55674, 15674). Detiene su propio broker, confirma una reserva con `200`, comprueba que el evento queda pendiente en Outbox y verifica la notificación tras restaurarlo. Reenvía el mismo evento y comprueba que solo queda una fila. También ensaya mensajes inválidos y reintentos agotados al detener su PostgreSQL. No ejecutes dos copias en paralelo.

Para parar solo estos entornos sin perder sus datos: `docker compose -p luckia-tests stop` y `docker compose -p luckia-resilience stop`.

**Desarrollo del frontal.** Con la API levantada, ejecuta `docker compose stop web` y `npm --prefix web start`. La etiqueta `api-base` de `web/src/index.html` configura la base. Por defecto, `/api` se sirve mediante el proxy de nginx o el proxy de desarrollo; este último admite `LUCKIA_API_PROXY_TARGET` (por defecto `http://localhost:5080`).

Si personalizas los puertos en `.env`, Angular no los lee automáticamente. Usa el mismo `WEB_PORT` que espera la API para el origen de SignalR y apunta el proxy a `API_PORT`. Por ejemplo, para `WEB_PORT=4300` y `API_PORT=5088`, en PowerShell:

```powershell
$env:LUCKIA_API_PROXY_TARGET = 'http://localhost:5088'
npm --prefix web start -- --port 4300
```

## Decisiones

### 1. Validación en cada frontera

**Contexto.** Un cliente puede prescindir de la SPA. **Decisión.** Los formularios tipados dan respuesta inmediata; HTTP comprueba el formato de fecha con zona; FluentValidation informa de los errores de entrada por campo; los objetos de valor y el agregado protegen las invariantes, con excepciones tipadas traducidas a ProblemDetails. **Alternativas.** Validar solo en el controlador o devolver `Result` en cada firma. **Consecuencia.** Algunas comprobaciones se repiten para mejorar la experiencia, sin hacer depender el dominio de HTTP.

### 2. Mediador para operaciones locales

**Contexto.** Cinco operaciones comparten validación y registro. **Decisión.** MediatR 12.5.0 (Apache-2.0 según su paquete), un handler por operación y behaviors comunes. **Alternativas.** Dispatcher propio o mediador generado. **Consecuencia.** Se acepta una llamada indirecta para no mantener un pipeline propio. No se presupone una mejora de rendimiento ni se usa un bus distribuido para comandos locales.

### 3. Solape y concurrencia

**Contexto.** Dos solicitudes pueden observar el mismo intervalo libre. **Decisión.** Intervalos `[inicio, fin)` y Specification traducible a SQL. `FOR UPDATE` serializa cambios del mismo ID. Antes de escribir, un bloqueo transaccional por hash de recurso evita carreras de escritura entre IDs distintos en el índice GiST; la exclusión `btree_gist` impide solapes de confirmadas para un mismo recurso. **Alternativas.** Serializable con reintentos o bloqueo global; una versión por fila no protege dos filas distintas. **Consecuencia.** Se necesita PostgreSQL y permiso para crear la extensión. Una colisión de hash solo serializa más recursos. Solo la violación `23P01` de la restricción concreta se traduce a `409`; una transición inválida mantiene prioridad y devuelve `422`.

### 4. Outbox e idempotencia

**Contexto.** Guardar la reserva y publicar el evento por separado podría perder la notificación. **Decisión.** Guardar ambos juntos, publicar en segundo plano, marcar procesado tras la confirmación del broker y deduplicar en el Worker por `EventId` único. **Alternativas.** Publicar directamente o usar una biblioteca de Outbox. **Consecuencia.** La notificación es eventual. Una caída puede repetir la entrega, no la fila. Deduplicar por `BookingId` descartaría eventos legítimos de confirmación y cancelación.

### 5. Tabla genérica con Angular

**Contexto.** La elección del frontal estaba abierta. **Decisión.** Angular standalone por familiaridad con el framework, formularios reactivos tipados y plantillas proyectadas. `GenericTable` recibe cabecera, filas y clave, y emite el elemento por clic o Enter. La vista consumidora decide adónde navegar. **Alternativas.** React o una tabla específica de reservas. **Consecuencia.** Algo más de marcado y pruebas propias a cambio de una tabla independiente del dominio, sin librería de estado global.

## Límites y uso de IA

El entorno es local y usa datos ficticios. No incluye autenticación ni envío real de correo. Está pensado para una instancia de API/publicador y un Worker, sin garantía de orden global de los eventos. El stack conserva sus volúmenes y no elimina mensajes procesados automáticamente.

Se usó OpenAI Codex para analizar el enunciado, implementar, revisar código, documentar y automatizar las pruebas y la grabación con Playwright y FFmpeg. El vídeo combina capturas de la aplicación con diagramas y extractos de resultados locales; no representa una ejecución alojada de CI.

## Qué haría con más tiempo

Mediría la antigüedad de la Outbox y activaría alertas de DLQ. Antes de escalar, separaría permisos por servicio, definiría retención y probaría la coordinación entre publicadores y la distribución de SignalR entre instancias.
