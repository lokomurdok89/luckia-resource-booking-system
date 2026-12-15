![Agenda de Room-A: 10:00–11:00 confirmada; la solicitud de 10:30–11:30 recibe 409 al intentar confirmar y sigue pendiente; la de las 11:00 es adyacente.](docs/visual/banner.svg)

# Luckia | Resource Booking System

Crea, confirma y cancela reservas de recursos. El listado y el detalle se actualizan **en tiempo real**, sin recargar. Si dos solicitudes para el mismo recurso se solapan, **solo una puede confirmarse**. La API responde `409` al otro intento y mantiene esa reserva pendiente.

<p>
  <img src="docs/visual/dotnet.svg" alt=".NET 8" height="25">
  <img src="docs/visual/angular.svg" alt="Angular 20.3" height="25">
  <img src="docs/visual/postgresql.svg" alt="PostgreSQL 17" height="25">
  <img src="docs/visual/rabbitmq.svg" alt="RabbitMQ 4.3.2" height="25">
  <img src="docs/visual/signalr.svg" alt="SignalR" height="25">
  <img src="docs/visual/tracing.svg" alt="OpenTelemetry · Jaeger" height="25">
  <img src="docs/visual/compose.svg" alt="Docker Compose" height="25">
</p>

[![Bookings CI · estado de main](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/workflows/ci.yml) · [CI #2 · 60/60 pruebas](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/runs/49650912419) · [CA1–CA12](docs/cumplimiento.md) · [Cinco bonus](#bonus)

[Demo](#demostración) · [Capturas](#capturas) · [Arquitectura](#arquitectura) · [Arranque](#arranque) · [Pruebas](#pruebas) · [ADR](#decisiones)

## Demostración

https://github.com/user-attachments/assets/ea7c70e0-048e-4339-86c3-31dc11753d7b

[Descargar el MP4 · 1:15](https://github.com/lokomurdok89/luckia-resource-booking-system/raw/refs/heads/main/docs/demo/luckia-resumen.mp4) · 1080p · Texto en español, sin audio. En local, abre `docs/demo/luckia-resumen.mp4`.

## Capturas

[Listado por recurso](docs/screenshots/list.png) · [Conflicto de horario](docs/screenshots/detail.png) · [Ampliar formulario móvil](docs/screenshots/form.png)

<p align="center">
  <a href="docs/screenshots/list.png"><img src="docs/screenshots/list.png" width="350" alt="Listado filtrado por recurso: una reserva confirmada y otra pendiente"></a>
  <a href="docs/screenshots/detail.png"><img src="docs/screenshots/detail.png" width="350" alt="Confirmación rechazada por solape (HTTP 409); la reserva queda pendiente"></a>
  <a href="docs/screenshots/form.png"><img src="docs/screenshots/form.png" width="72" alt="Validaciones de campos obligatorios en el formulario móvil"></a>
</p>

## Arquitectura

### Servicios en ejecución

Angular envía comandos y consultas por HTTP. SignalR avisa a las vistas abiertas para que consulten la API de nuevo. La API .NET 8 guarda la reserva y la **Outbox** en PostgreSQL; un publicador en la propia API reenvía los eventos a RabbitMQ. El **Worker** es otro proceso: registra notificaciones simuladas y no envía correos. OpenTelemetry exporta a Jaeger la traza desde el POST hasta el consumidor.

Los dos bloques PostgreSQL representan una sola base con esquemas separados. **Pulsa un diagrama para ampliarlo.** [Guía de arquitectura y diagnóstico](docs/architecture/README.md).

[![Mapa de ejecución: Angular y SignalR, API .NET 8, PostgreSQL, Outbox, RabbitMQ, Worker y trazas en Jaeger.](docs/architecture/archify/system.png)](docs/architecture/archify/system.png)

<details>
<summary>Ver flujo de reservas en Mermaid (sin telemetría) y diseño editable de Archify</summary>

```mermaid
flowchart TB
    accTitle: Servicios en ejecución y persistencia
    accDescr: La API guarda reservas y eventos. El publicador de la API envía los eventos por RabbitMQ a un Worker independiente que persiste notificaciones.
    UI["Angular · nginx"] <-->|HTTP y SignalR| HTTP
    subgraph API["API · .NET 8"]
        HTTP["Casos de uso"]
        PUB["Outbox Publisher"]
    end
    HTTP -->|Lee y escribe| B
    PUB -->|Lee y marca| B
    PUB -->|Eventos V1| MQ["RabbitMQ"]
    MQ -->|Entrega| W["Notifications Worker"]
    W -->|Inserta| N
    B[("PostgreSQL<br/>Reservas y Outbox")]
    N[("PostgreSQL<br/>Notificaciones")]
```

[Diseño editable de Archify](docs/architecture/archify/system.json)

</details>

### Arquitectura hexagonal y dependencias

Aquí las flechas son **referencias de compilación**, no llamadas en ejecución. El negocio no depende de ASP.NET, EF Core ni RabbitMQ.

[![Referencias de compilación: API a Infrastructure, Infrastructure a Application y Contracts, Application a Domain y Worker a Contracts.](docs/architecture/archify/dependencies.png)](docs/architecture/archify/dependencies.png)

[Ver Mermaid en la guía](docs/architecture/README.md#dependencias) · [JSON editable](docs/architecture/archify/dependencies.json)

- **[Domain](src/Bookings.Domain/).** Agregado `Booking`, objetos de valor, transiciones y Specification de solape.
- **[Application](src/Bookings.Application/).** Casos de uso, puertos y comportamientos transversales. Solo referencia Domain entre los proyectos propios.
- **[Infrastructure](src/Bookings.Infrastructure/).** Adaptadores EF Core y RabbitMQ: repositorio, Unit of Work y Outbox.
- **[API](src/Bookings.Api/), [Contracts](src/Bookings.Contracts/) y [Worker](src/Bookings.Notifications.Worker/).** HTTP, contratos V1 y consumidor independiente. El Worker solo referencia Contracts y tiene su propio esquema en PostgreSQL.
- **[web/src/app](web/src/app/).** `core` configura HTTP; `features/bookings` contiene las vistas y el cliente tipado; `shared` contiene la tabla genérica.

Una reserva nace **Pendiente**. Puede confirmarse si no se solapa con otra confirmada del mismo recurso. Tanto Pendiente como Confirmada pueden pasar a Cancelada, que es terminal.

[![Ciclo de vida: al crear queda pendiente, al confirmar sin solape pasa a confirmada; ambos estados admiten cancelación.](docs/architecture/archify/lifecycle.png)](docs/architecture/archify/lifecycle.png)

[Ver Mermaid en la guía](docs/architecture/README.md#estados) · [JSON editable](docs/architecture/archify/lifecycle.json)

### CQRS y Pipeline Behaviors

El controlador adapta cinco operaciones REST a **tres comandos y dos consultas**. MediatR despacha un handler por operación. `LoggingBehavior` registra la duración y `ValidationBehavior` agrupa errores por campo antes del handler. Las escrituras pasan por el agregado y Unit of Work; las lecturas usan DTO y filtran, ordenan y paginan en SQL sin tracking. No hay una base de lectura separada.

[![El pipeline registra y valida antes del handler. Los comandos usan el agregado y Unit of Work; las consultas leen sin seguimiento.](docs/architecture/archify/cqrs.png)](docs/architecture/archify/cqrs.png)

[Ver Mermaid en la guía](docs/architecture/README.md#cqrs) · [JSON editable](docs/architecture/archify/cqrs.json)

## Eventos, Outbox y RabbitMQ

### Qué garantiza una confirmación

El [handler](src/Bookings.Application/Features/Bookings/ConfirmBooking/ConfirmBookingHandler.cs) valida la transición y comprueba el solape con una [Specification](src/Bookings.Domain/Specifications/ConfirmedOverlappingBookingSpec.cs). El agregado registra `BookingConfirmed`; la [unidad de trabajo](src/Bookings.Infrastructure/Persistence/Services/BookingUnitOfWork.cs) guarda **la reserva y `BookingConfirmedV1` en la misma transacción**.

[![El 200 acredita el commit. La respuesta no espera al publicador; el broker confirma la publicación y entrega al Worker de forma independiente.](docs/architecture/archify/sequence.png)](docs/architecture/archify/sequence.png)

<details>
<summary>Ver Mermaid y diseño editable de Archify</summary>

```mermaid
---
config:
  sequence:
    width: 96
    height: 48
    actorMargin: 15
    messageMargin: 22
    mirrorActors: false
---
sequenceDiagram
    accTitle: Confirmación de una reserva sin solapes
    accDescr: Tras el commit, la respuesta HTTP no espera al publicador. El broker confirma la publicación y entrega al Worker de forma independiente.
    participant UI as Angular
    participant A as API
    participant DB as PostgreSQL
    participant Q as RabbitMQ
    participant W as Worker
    UI->>A: POST<br/>…/confirm
    A->>DB: Bloqueo de fila<br/>y consulta
    A->>DB: Reserva<br/>y Outbox
    DB-->>A: Commit
    par Cliente
        A--)UI: SignalR: ID
        A-->>UI: 200 Confirmed
    and Outbox
        A->>DB: Leer Outbox
        A->>Q: BookingConfirmedV1
        par Publicador
            Q-->>A: Confirmación
            A->>DB: Marcar envío
        and Consumidor
            Q->>W: Evento V1
            W->>DB: Insertar si EventId es nuevo
            W-->>Q: ACK
        end
    end
```

[Diseño editable de Archify](docs/architecture/archify/sequence.json)

</details>

El `200` no significa que el aviso ya se haya entregado. El publicador solo marca la fila tras la confirmación del broker; este puede entregar antes o después. El Worker inserta por `EventId` y envía su ACK tras guardar o reconocer el duplicado. SignalR no decide si se confirma la reserva.

### Mensajería

[![RabbitMQ dirige las dos claves V1 a la cola principal. Un rechazo sin reencolar pasa por el exchange de errores hacia la DLQ.](docs/architecture/archify/rabbitmq.png)](docs/architecture/archify/rabbitmq.png)

[Ver Mermaid en la guía](docs/architecture/README.md#rabbitmq) · [JSON editable](docs/architecture/archify/rabbitmq.json)

- **Eventos.** El exchange `bookings.events` (topic) dirige `booking.confirmed.v1` y `booking.cancelled.v1` a `bookings.notifications`. `BookingCreated` es interno.
- **Errores.** Ante persistencia fallida, el Worker reintenta (tres intentos en total por defecto). Los mensajes inválidos o que agotan intentos se rechazan sin reencolar. `bookings.dead` (direct) dirige `notification.failed` a `bookings.notifications.dlq`.

[Topología declarada en código](src/Bookings.Messaging/BookingTopology.cs) · [Seguir una reserva en Jaeger](docs/architecture/README.md#seguir-una-reserva-en-jaeger) · [Contrato HTTP y eventos V1](docs/contract.md)

## Concurrencia y resiliencia

| Escenario | Garantía observable |
| --- | --- |
| Dos confirmaciones solapadas | Un bloqueo transaccional por recurso y la exclusión GiST evitan que ambas se confirmen. [Una recibe 200 y otra 409](tests/Bookings.Api.IntegrationTests/Persistence/BookingConcurrencyTests.cs). |
| RabbitMQ no responde | La confirmación se guarda. El evento queda en Outbox y el Worker registra el aviso al recuperar el broker. [Ensayo de recuperación](scripts/verify-messaging.mjs). |
| El mismo mensaje llega dos veces | Un `EventId` genera una sola notificación; una cancelación posterior tiene otro ID. [Ensayo de reentrega](scripts/verify-messaging.mjs). |

El intervalo es **semiabierto**: 10:00–11:00 no se solapa con 11:00–12:00. Si RabbitMQ devuelve un mensaje sin ruta, [el publicador aplaza los de esa reserva](tests/Bookings.Api.IntegrationTests/Messaging/OutboxRejectionTests.cs) sin bloquear el lote. La fila sigue en PostgreSQL; solo el plazo de reintento se mantiene en memoria.

## Arranque

Necesitas **Docker con Compose v2 o posterior** (contenedores Linux) y **Node.js 24 LTS**. Desde la raíz, ejecuta [el inicializador](scripts/init.mjs):

```sh
node scripts/init.mjs
```

Genera las claves en `.env` si no existe. Consérvalo junto con los volúmenes y no lo publiques. Si el inicializador termina sin errores, levanta la pila:

```sh
docker compose up -d --build --wait
```

Compose compila la API, el Worker y Angular. En el primer arranque, espera a que [el estado de la API](http://localhost:5080/health) indique `Healthy`.

| Servicio | Acceso local | Puerto del host |
| --- | --- | ---: |
| Angular · nginx | [Abrir reservas](http://localhost:4200/bookings) | 4200 |
| API .NET | [Swagger](http://localhost:5080/swagger) · [Salud](http://localhost:5080/health) | 5080 |
| PostgreSQL | Base `bookings` | 55432 |
| RabbitMQ | [Consola](http://localhost:15672) · usuario `bookings`, clave en `RABBITMQ_PASSWORD` | 15672 · 55672 AMQP |
| Notifications Worker | `docker compose logs --tail 30 worker` | Sin puerto |
| Jaeger | [Buscar trazas](http://localhost:16686) | 16686 |

### Reproducir el conflicto

En una base nueva, filtra por **Room-A**. La [semilla](src/Bookings.Infrastructure/Persistence/Seeders/BookingDemoSeeder.cs) crea tres reservas para el día siguiente en UTC; la aplicación muestra la hora local. Abre una fila con clic o **Enter**.

| Intervalo UTC | Estado inicial | Qué comprobar |
| --- | --- | --- |
| 10:00–11:00 | Confirmada | Ocupa la sala hasta las 11:00. |
| 10:30–11:30 | Pendiente | Al confirmar aparece el conflicto y sigue pendiente. |
| 11:00–12:00 | Pendiente | Confirma porque el intervalo es adyacente. |

Deja el listado abierto y confirma la tercera reserva desde otra ventana. La fila cambia sin recargar. Cancélala desde el detalle para ver la segunda actualización. Para repetir el ensayo, crea reservas con otro recurso y fechas futuras: reiniciar no restablece los ejemplos.

**Detener y reanudar:** `docker compose stop` y `docker compose up -d`. [Puertos personalizados y desarrollo local](docs/architecture/README.md#desarrollo-local).

## Pruebas

**60 de 60 pruebas, recuperación y traza verificadas** en [GitHub Actions · ejecución #2](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/runs/49650912419), sobre `9f4ba51`. Las pruebas de integración usan PostgreSQL y RabbitMQ reales. El ensayo de resiliencia y la comprobación de la traza en Jaeger se ejecutan además de las 60 pruebas.

| Suite | Superadas | Qué comprueba |
| --- | ---: | --- |
| [Dominio](tests/Bookings.Domain.Tests/) | 11 | Estados, intervalos y solapes |
| [Aplicación](tests/Bookings.Application.Tests/) | 5 | Confirmación y validación |
| [Arquitectura](tests/Bookings.Architecture.Tests/) | 6 | Dependencias entre proyectos |
| [Integración](tests/Bookings.Api.IntegrationTests/) | 16 | HTTP, concurrencia, publicación y SignalR |
| [Angular](web/src/app/) | 18 | Formularios, tabla y recuperación |
| [Playwright](web/e2e/) | 4 | Flujos de reserva y dos vistas en vivo |
| **Total** | **60/60** | **38 .NET · 18 Angular · 4 E2E** |

Para repetirlas, añade **SDK .NET 8** y **Chrome** a los requisitos de arranque. Con Docker activo y `.env` inicializado, ejecuta desde la raíz:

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
```

`node scripts/verify-messaging.mjs` detiene y restaura RabbitMQ y PostgreSQL solo en su [entorno aislado](docs/architecture/README.md#entornos-de-prueba). Verifica recuperación, reentrega, deduplicación y DLQ.

### Qué dispara CI

| Cambio o evento | Comportamiento de [Bookings CI](.github/workflows/ci.yml) |
| --- | --- |
| Push o PR solo con `README.md` y/o `docs/**` | No dispara el workflow pesado. |
| Push o PR con algún archivo fuera de esas rutas | Ejecuta todas las pruebas y verificaciones, incluso si también cambia documentación. |
| Ejecución manual · `workflow_dispatch` | Ejecuta la suite completa. |

Una nueva ejecución automática sustituye a la anterior del mismo evento y rama o PR. Las manuales son independientes. [Matriz de CI](docs/cumplimiento.md#cuándo-se-ejecuta-ci).

## Bonus

| Implementación | Evidencia |
| --- | --- |
| SignalR | [Dos pestañas](web/e2e/bookings-live.spec.ts) actualizan listado y detalle sin perder foco ni borradores. |
| NetArchTest | [Reglas de dependencia](tests/Bookings.Architecture.Tests/HexagonalDependenciesTests.cs) sobre tipos, ensamblados y referencias. |
| OpenTelemetry y Jaeger | [Comprobación de la traza](scripts/e2e.mjs) desde el POST hasta el consumidor, incluido el parentesco de los spans. |
| Concurrencia | [Barrera de prueba](tests/Bookings.Api.IntegrationTests/Persistence/ConfirmationGate.cs) para que ambas solicitudes superen la consulta previa a la escritura. |
| GitHub Actions y Playwright | [Workflow](.github/workflows/ci.yml) con compilaciones, suites y [cuatro E2E](web/e2e/) contra la API real. |

## Decisiones

<details>
<summary><strong>01. ¿Dónde deben vivir las validaciones?</strong></summary>

**El problema**

Debo rechazar una reserva de 11:00 a 10:00 incluso si se omite el formulario.

**¿Qué decidí?**

| Dónde | Qué compruebo |
| --- | --- |
| [Formulario Angular](web/src/app/features/bookings/form/booking-form.validators.ts) | Que el fin sea posterior al inicio. |
| [Entrada HTTP](src/Bookings.Api/Serialization/OffsetDateJsonConverter.cs) | Que las fechas incluyan `Z` o un desfase horario. |
| [Comando de creación](src/Bookings.Application/Features/Bookings/CreateBooking/CreateBookingValidator.cs) | FluentValidation informa por campo: recurso, nombre, correo, inicio futuro e intervalo. |
| Dominio | [DateRange](src/Bookings.Domain/ValueObjects/DateRange.cs) rechaza intervalos vacíos o invertidos y [Booking](src/Bookings.Domain/Entities/Booking.cs) exige un inicio futuro en el alta. |

Elegí excepciones de dominio tipadas. El [middleware](src/Bookings.Api/Middleware/ApiErrorMiddleware.cs) centraliza su [traducción a `ProblemDetails`](src/Bookings.Api/Errors/ApiProblems.cs): `BookingOverlapException` produce un `409` con el código estable `booking.overlap`.

**¿Qué alternativas evalué?**

Frente al patrón `Result`, evito propagar el fallo capa por capa. Interrumpo la operación donde se infringe la regla y dejo HTTP fuera del dominio.

**¿Qué coste tiene esta decisión?**

Las firmas no muestran los errores posibles. Debo mantener su correspondencia con HTTP.

**¿Cómo lo comprobé?**

Verifiqué el aviso local y el `400` con [Playwright](web/e2e/bookings-workflow.spec.ts), los [límites del intervalo](tests/Bookings.Domain.Tests/ValueObjects/DateRangeTests.cs) y el [conflicto `409`](tests/Bookings.Api.IntegrationTests/Http/BookingsHttpTests.cs).

</details>

<details>
<summary><strong>02. ¿Por qué elegí MediatR para coordinar los casos de uso?</strong></summary>

**El problema**

Quería medir las cinco operaciones y validar las peticiones sin repetir esa lógica en cada caso de uso.

**¿Qué decidí?**

Con [MediatR 12.5.0](src/Bookings.Application/Bookings.Application.csproj) (Apache-2.0) [registré dos pasos](src/Bookings.Application/DependencyInjection.cs). [LoggingBehavior](src/Bookings.Application/Behaviors/LoggingBehavior.cs) registra el tipo de petición y su duración, incluso si falla. [ValidationBehavior](src/Bookings.Application/Behaviors/ValidationBehavior.cs) reúne los errores por campo y, si hay alguno, evita que se ejecute el handler.

No añadí `TransactionBehavior` porque el commit ya está centralizado. Al confirmar, [BookingUnitOfWork](src/Bookings.Infrastructure/Persistence/Services/BookingUnitOfWork.cs) guarda la reserva y el evento de Outbox en la misma transacción.

**¿Qué alternativas evalué?**

Un despachador propio requiere mantener el mecanismo de ejecución. Frente a un mediador generado al compilar, elegí MediatR por la sencillez de integrarlo con los validadores, sin asumir que sea más rápido.

**¿Qué coste tiene esta decisión?**

Para seguir una confirmación tengo que localizar el handler del comando que envío con `Send` y revisar el orden de los pasos registrados.

**¿Cómo lo comprobé?**

En las [pruebas de ValidationBehavior](tests/Bookings.Application.Tests/Behaviors/ValidationBehaviorTests.cs) verifiqué que un comando inválido detiene la ejecución y que uno válido devuelve el resultado del siguiente paso.

</details>

<details>
<summary><strong>03. ¿Cómo evito una doble reserva bajo concurrencia?</strong></summary>

**El problema**

Dos equipos solicitan `Room-A` de 10:00 a 11:00 y de 10:30 a 11:30. Ambos pueden ver la sala libre antes de confirmar.

**¿Qué decidí?**

Modelé los [intervalos](src/Bookings.Domain/ValueObjects/DateRange.cs) como `[inicio, fin)`: si una reserva termina a las 11:00, otra puede empezar a esa hora. Con la [Specification](src/Bookings.Domain/Specifications/ConfirmedOverlappingBookingSpec.cs) busco solapes con reservas ya confirmadas del mismo recurso.

Si ambas peticiones superan esa consulta, el [bloqueo por recurso](src/Bookings.Infrastructure/Persistence/Services/BookingUnitOfWork.cs) ordena las escrituras. La [restricción de exclusión GiST](src/Bookings.Infrastructure/Persistence/Migrations/20261215171001_InitialBookings.cs) impide que PostgreSQL acepte dos confirmaciones solapadas.

**¿Qué alternativas evalué?**

`RowVersion` detectaría dos cambios sobre la misma fila. Aquí cada equipo modifica una reserva distinta: ambas versiones podrían seguir vigentes aunque los horarios se solapen.

**¿Qué coste tiene esta decisión?**

Necesito `btree_gist`. El bloqueo puede retrasar otra confirmación de la misma sala aunque los horarios no se solapen.

**¿Cómo lo comprobé?**

En la [prueba concurrente](tests/Bookings.Api.IntegrationTests/Persistence/BookingConcurrencyTests.cs) forcé a ambas peticiones a superar la consulta previa. Una obtuvo `200` y generó el único evento de confirmación. La otra recibió `409` y su reserva siguió pendiente.

</details>

<details>
<summary><strong>04. ¿Qué sucede si RabbitMQ deja de estar disponible?</strong></summary>

**El problema**

Si RabbitMQ está caído, quiero confirmar la reserva sin perder el aviso pendiente.

**¿Qué decidí?**

Guardo la reserva y el evento en [una misma transacción](src/Bookings.Infrastructure/Persistence/Services/BookingUnitOfWork.cs). El [publicador de la API](src/Bookings.Infrastructure/Messaging/OutboxPublisher.cs) reintenta los envíos pendientes y solo marca la fila de la Outbox como procesada tras la confirmación de RabbitMQ.

**¿Qué alternativas evalué?**

Si publicara directamente después del commit y el envío fallara, no tendría un registro persistente del aviso pendiente.

**¿Qué coste tiene esta decisión?**

Si RabbitMQ acepta el mensaje y el publicador cae antes de guardar la marca, al reiniciar volverá a publicarlo. Es el coste de la entrega «al menos una vez».

Hice idempotente la escritura del [Worker](src/Bookings.Notifications.Worker/Persistence/NotificationStore.cs): solo guarda una notificación por `EventId`. Usar el ID de la reserva descartaría una cancelación posterior.

**¿Cómo lo comprobé?**

En el [ensayo de recuperación](scripts/verify-messaging.mjs) detuve RabbitMQ y confirmé una reserva: obtuve `200` y un evento pendiente. Tras recuperar el servicio, reenvié el evento y comprobé que seguía habiendo una sola notificación.

</details>

<details>
<summary><strong>05. ¿Por qué elegí Angular y una tabla reutilizable?</strong></summary>

**El problema**

Quería abrir el detalle con un clic o con Enter sin que la tabla conociera las reservas ni las rutas de la aplicación.

**¿Qué decidí?**

Elegí Angular standalone por sus formularios tipados y la proyección de plantillas. El [listado](web/src/app/features/bookings/list/booking-list.html) aporta la cabecera y las celdas: ahí doy formato a las fechas y traduzco el estado de la reserva.

En [GenericTable](web/src/app/shared/generic-table/generic-table.html) mantengo la estructura de tabla, indico la carga con `aria-busy` y permito enfocar cada fila con el teclado. Tanto el clic como Enter emiten el elemento. El [listado decide cómo abrir el detalle](web/src/app/features/bookings/list/booking-list.ts).

**¿Qué alternativas evalué?**

Una tabla específica de reservas exigiría menos configuración, pero ligaría el manejo del teclado a esas columnas. Con plantillas puedo cambiarlas sin tocar la interacción.

**¿Qué coste tiene esta decisión?**

Cada vista debe aportar las plantillas, la clave de fila, el número de columnas y un título accesible (`caption`).

**¿Cómo lo comprobé?**

En las [pruebas del componente](web/src/app/shared/generic-table/generic-table.spec.ts) verifiqué que las filas admiten foco, que el clic y Enter emiten el objeto original y que la tabla distingue «Cargando» de «Sin coincidencias».

</details>

## Documentación

- [Contrato HTTP y eventos V1](docs/contract.md): peticiones, respuestas, errores y fechas.
- [Guía de arquitectura](docs/architecture/README.md): dependencias, casos de uso y operación. [JSON editables de Archify](docs/architecture/README.md#diagramas-editables).
- [Matriz de cumplimiento CA1–CA12](docs/cumplimiento.md): escenarios, resultados y límites de la verificación.

## Qué haría con más tiempo

Mediría la antigüedad de los eventos pendientes y alertaría si crece la DLQ. Antes de añadir réplicas, probaría la coordinación entre publicadores y la distribución de avisos por SignalR. Hoy se supone una instancia de API y un Worker, sin orden global de eventos.

## Uso de IA

Utilicé OpenAI Codex para analizar el enunciado, implementar y revisar código, preparar pruebas y documentación y automatizar la demo con Playwright y FFmpeg. El vídeo usa datos ficticios. El entorno es local, sin autenticación en la aplicación ni envío real de correos.
