# Luckia | Resource Booking System

Dos equipos solicitan la misma sala en horarios que se solapan. **Solo uno puede confirmar.** La otra reserva sigue pendiente y la API devuelve `409`. Si RabbitMQ está caído, la confirmación se guarda y la notificación espera.

[![Bookings CI · main](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/workflows/ci.yml) ![.NET 8](https://img.shields.io/badge/.NET-8-176553?style=flat) ![Angular 20.3](https://img.shields.io/badge/Angular-20.3-176553?style=flat) ![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-176553?style=flat) ![RabbitMQ 4.3.2](https://img.shields.io/badge/RabbitMQ-4.3.2-176553?style=flat)

[Demo](#demostración) · [Arranque](#arranque) · [Arquitectura](#arquitectura) · [Resiliencia](#concurrencia-y-resiliencia) · [60 pruebas](#pruebas) · [Bonus](#bonus) · [ADR](#decisiones) · [Guía](docs/architecture/README.md)

## Demostración

<p align="center">
  <a href="https://github.com/lokomurdok89/luckia-resource-booking-system/raw/refs/heads/main/docs/demo/luckia-resumen.mp4">
    <img src="docs/demo/portada-resumen.png" width="640" alt="Abrir el MP4 de 1:15: reservas solapadas, dos ventanas y recuperación de RabbitMQ">
  </a>
</p>

<p align="center">
  <a href="https://github.com/lokomurdok89/luckia-resource-booking-system/raw/refs/heads/main/docs/demo/luckia-resumen.mp4"><strong>Abrir el vídeo · 1:15</strong></a> · 1080p · Texto en español, sin audio
</p>

La portada enlaza al MP4 privado. Si se descarga, ábrelo en tu reproductor. Con el proyecto clonado, abre `docs/demo/luckia-resumen.mp4`.

## Arranque

Necesitas **Docker con Compose v2 o posterior** (contenedores Linux) y **Node.js 24 LTS**. Desde la raíz, ejecuta `node scripts/init.mjs`. [El inicializador](scripts/init.mjs) genera las claves en `.env` solo si no existe. Conserva el archivo junto con los volúmenes y no lo publiques.

Si la preparación termina sin errores, levanta todo con un comando:

```sh
docker compose up -d --build --wait
```

Docker compila la API, el Worker y Angular. En el primer arranque, espera a que [el estado de la API](http://localhost:5080/health) indique `Healthy`.

| Servicio | Acceso local | Puerto del host |
| --- | --- | ---: |
| Angular · nginx | [Abrir reservas](http://localhost:4200/bookings) | 4200 |
| API .NET | [Swagger](http://localhost:5080/swagger) · [Salud](http://localhost:5080/health) | 5080 |
| PostgreSQL | Base `bookings` | 55432 |
| RabbitMQ | [Consola](http://localhost:15672) · usuario `bookings`, clave en `RABBITMQ_PASSWORD` | 15672 · 55672 AMQP |
| Notifications Worker | `docker compose logs --tail 30 worker` | Sin puerto |
| Jaeger | [Buscar trazas](http://localhost:16686) | 16686 |

### Reproducir el conflicto

En una base nueva, filtra por **Room-A**. La [semilla](src/Bookings.Infrastructure/Persistence/Seeders/BookingDemoSeeder.cs) crea tres reservas para el día siguiente en UTC. La pantalla muestra tu hora local. Abre las filas con clic o **Enter**.

| Intervalo UTC | Estado inicial | Qué comprobar |
| --- | --- | --- |
| 10:00–11:00 | Confirmada | Ocupa la sala hasta las 11:00. |
| 10:30–11:30 | Pendiente | Al confirmar, aparece el conflicto y sigue pendiente. |
| 11:00–12:00 | Pendiente | Se confirma porque empieza justo al terminar la primera. |

Deja el listado abierto y confirma la tercera reserva desde otra ventana. La fila cambia sin recargar. Cancélala desde el detalle para ver la segunda actualización. Para repetir el ensayo, usa **Nueva reserva** con otro recurso y fechas futuras: reiniciar no restablece los ejemplos.

**Detener y reanudar:** `docker compose stop` y `docker compose up -d`. Consulta [puertos personalizados y desarrollo local](docs/architecture/README.md#desarrollo-local) si algún puerto está ocupado.

## Arquitectura

La API ejecuta los casos de uso y aloja el publicador de la Outbox. **El Worker es otro proceso**: consume eventos y registra una notificación simulada en su propio esquema. No envía correos.

[![Angular usa la API por HTTP y recibe avisos SignalR. El publicador de la API envía los eventos de la Outbox a RabbitMQ y el Worker guarda las notificaciones.](docs/architecture/archify/system.png)](docs/architecture/archify/system.png)

<details>
<summary>Ver diagrama Mermaid y fuente de Archify</summary>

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

**Pulsa cualquier diagrama para ampliarlo.** Las flechas muestran comunicación en ejecución. Los cilindros representan tablas de una misma base. Las [referencias de compilación](docs/architecture/README.md#dependencias) siguen otra dirección: Infrastructure implementa los puertos de Application, que solo referencia Domain entre los proyectos de la solución.

| Carpeta | Responsabilidad |
| --- | --- |
| [Domain](src/Bookings.Domain/) | El agregado `Booking`, sus objetos de valor, reglas de transición y eventos internos. |
| [Application](src/Bookings.Application/) | Tres comandos y dos consultas con MediatR. Un handler por operación, registro de tiempos y validación con FluentValidation. |
| [Infrastructure](src/Bookings.Infrastructure/) | EF Core, repositorio, Unit of Work y Outbox. Las lecturas sin seguimiento filtran, ordenan y paginan en SQL. |
| [Api](src/Bookings.Api/) | Composición, cinco operaciones REST, `ProblemDetails`, salud y SignalR. |
| [Contracts](src/Bookings.Contracts/) · [Worker](src/Bookings.Notifications.Worker/) | Contratos V1 y consumidor independiente. El Worker solo referencia Contracts entre los proyectos propios. |
| [web/src/app](web/src/app/) | Angular standalone: `core` configura HTTP, `features/bookings` reúne vistas y cliente tipado, `shared` contiene la tabla genérica. |

### Qué garantiza una confirmación

El [handler](src/Bookings.Application/Features/Bookings/ConfirmBooking/ConfirmBookingHandler.cs) comprueba el estado y consulta la [Specification de solape](src/Bookings.Domain/Specifications/ConfirmedOverlappingBookingSpec.cs). Si la reserva puede confirmarse, el agregado registra `BookingConfirmed`. La [unidad de trabajo](src/Bookings.Infrastructure/Persistence/Services/BookingUnitOfWork.cs) despacha ese evento y guarda la reserva y el mensaje `BookingConfirmedV1` en **una sola transacción**.

[![Tras el commit, el cliente recibe el estado confirmado. La publicación de la Outbox y el consumo no bloquean la respuesta.](docs/architecture/archify/sequence.png)](docs/architecture/archify/sequence.png)

<details>
<summary>Ver diagrama Mermaid y fuente de Archify</summary>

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

El `200` acredita el commit, no la entrega de la notificación. El broker puede entregar el mensaje antes de que la API marque la fila como procesada. Si falla el aviso de SignalR, el commit sigue siendo válido. Al reconectar, las vistas consultan de nuevo la API.

### Mensajería

[El publicador](src/Bookings.Infrastructure/Messaging/OutboxPublisher.cs) consulta hasta 20 pendientes por segundo. Solo marca una fila tras la confirmación del broker. La cancelación sigue el mismo flujo con `BookingCancelledV1` y motivo opcional. `BookingCreated` es interno.

La [topología durable](src/Bookings.Messaging/BookingTopology.cs) tiene dos rutas:

- **Eventos.** El exchange `bookings.events` (topic) dirige `booking.confirmed.v1` y `booking.cancelled.v1` a `bookings.notifications`.
- **Errores.** El exchange `bookings.dead` (direct) dirige `notification.failed` a `bookings.notifications.dlq`.

El [consumidor](src/Bookings.Notifications.Worker/Messaging/NotificationsConsumer.cs) rechaza mensajes inválidos sin reencolarlos. Ante fallos de persistencia reintentables hace tres intentos en total, con esperas de 250 y 500 ms. Al agotarlos, el mensaje pasa a la cola de errores (DLQ).

## Concurrencia y resiliencia

| Escenario y protección | Resultado y prueba |
| --- | --- |
| **Dos confirmaciones solapadas.** Aunque ambas vean la sala libre, PostgreSQL aplica un bloqueo por recurso y una restricción de exclusión GiST. | [Una recibe 200 y la otra 409](tests/Bookings.Api.IntegrationTests/Persistence/BookingConcurrencyTests.cs). Solo la primera genera un evento. |
| **RabbitMQ no responde.** La Outbox conserva el evento junto a la reserva. El publicador vuelve a intentarlo. | [La API devuelve 200](scripts/verify-messaging.mjs). Al volver el broker, el Worker registra el aviso. |
| **El mensaje llega dos veces.** `EventId` es clave primaria. El Worker ignora el duplicado y confirma la entrega. | [Una sola notificación](scripts/verify-messaging.mjs) para ese evento, sin descartar una cancelación posterior. |

Un mensaje sin ruta tampoco debe bloquear otras reservas. El publicador [aplaza 30 segundos los eventos de esa reserva](tests/Bookings.Api.IntegrationTests/Messaging/OutboxRejectionTests.cs). El plazo está en memoria; el evento sigue en PostgreSQL.

## Pruebas

**60 de 60 pruebas superadas** en local (`0adea30`) y en la [ejecución #1 de GitHub Actions](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/runs/49644429843). Las pruebas de integración usan PostgreSQL y RabbitMQ reales. El estado del pipeline incluye además un ensayo de resiliencia independiente.

| Suite | Superadas | Qué comprueba |
| --- | ---: | --- |
| [Dominio](tests/Bookings.Domain.Tests/) | 11 | Estados, intervalos y solapes |
| [Aplicación](tests/Bookings.Application.Tests/) | 5 | Confirmación y pipeline de validación |
| [Arquitectura](tests/Bookings.Architecture.Tests/) | 6 | Dependencias de los seis proyectos |
| [Integración](tests/Bookings.Api.IntegrationTests/) | 16 | HTTP, concurrencia, publicación y SignalR |
| [Angular](web/src/app/) | 18 | Formularios, tabla, navegación y recuperación |
| [Playwright](web/e2e/) | 4 | Flujos de reserva y dos vistas en vivo |
| **Total** | **60/60** | **38 .NET · 18 Angular · 4 E2E** |

Para repetirlas, añade **SDK .NET 8** y **Chrome** a los requisitos de arranque. Desde la raíz, con Docker activo y `.env` inicializado:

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

**Ensayo adicional de resiliencia.** `node scripts/verify-messaging.mjs` interrumpe RabbitMQ y PostgreSQL en un [entorno aislado](docs/architecture/README.md#entornos-de-prueba). En la primera ejecución de CI, Compose rechazó `start --wait` al recuperar el broker. El [script corregido](scripts/verify-messaging.mjs) espera hasta 150 s por servicio y pasó localmente las comprobaciones de recuperación, duplicados y DLQ. [Estado de CI · main](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/workflows/ci.yml).

## Bonus

| Implementación | Evidencia |
| --- | --- |
| SignalR | [Dos pestañas](web/e2e/bookings-live.spec.ts) actualizan listado y detalle sin perder el foco ni los borradores. |
| NetArchTest | [Reglas de dependencia](tests/Bookings.Architecture.Tests/HexagonalDependenciesTests.cs) sobre tipos, ensamblados y referencias declaradas. |
| OpenTelemetry y Jaeger | [Verificación de trazas](scripts/e2e.mjs) desde el POST hasta el consumidor, incluido el parentesco entre spans. |
| Concurrencia | [Barrera de prueba](tests/Bookings.Api.IntegrationTests/Persistence/ConfirmationGate.cs) para que ambas solicitudes superen la consulta previa antes de escribir. |
| GitHub Actions y Playwright | [Workflow](.github/workflows/ci.yml) de compilación y pruebas. Los [cuatro E2E](web/e2e/) usan la API real y el script comprueba la traza en Jaeger. |

## Decisiones

<details>
<summary><strong>1. Validación · ¿Qué comprueba cada capa?</strong></summary>

**Contexto.** Un cliente puede omitir el formulario. **Decisión.** Angular da respuesta inmediata, HTTP exige fechas con zona y FluentValidation informa por campo. Los objetos de valor y el agregado protegen las invariantes. Las excepciones tipadas permiten traducir los errores a `ProblemDetails` en un solo lugar.

**Alternativas.** Validar solo en el controlador o propagar `Result` en cada firma. **Consecuencia.** Algunas reglas se repiten, pero el dominio no depende de HTTP. [Prueba del pipeline](tests/Bookings.Application.Tests/Behaviors/ValidationBehaviorTests.cs).

</details>

<details>
<summary><strong>2. Mediador · ¿Por qué MediatR?</strong></summary>

**Contexto.** Cinco operaciones comparten registro y validación. **Decisión.** MediatR 12.5.0 (Apache-2.0 según el paquete) permite [registrar ambos behaviors](src/Bookings.Application/DependencyInjection.cs) sin construir un despachador.

**Alternativas.** Despacho propio o mediador generado. **Consecuencia.** Se acepta una llamada indirecta por simplicidad. No se presupone una mejora de rendimiento. El commit ya está centralizado y no requiere otro behavior.

</details>

<details>
<summary><strong>3. Solapes · ¿Por qué protegerlos también en PostgreSQL?</strong></summary>

**Contexto.** Dos filas distintas pueden superar la comprobación previa. **Decisión.** Intervalos semiabiertos `[inicio, fin)`, `FOR UPDATE` para un mismo ID, bloqueo por recurso al confirmar y [exclusión GiST](src/Bookings.Infrastructure/Persistence/Migrations/20261215171001_InitialBookings.cs) solo entre confirmadas.

**Alternativas.** Aislamiento serializable con reintentos o bloqueo global. Una versión por fila no cubre dos IDs. **Consecuencia.** Se necesita `btree_gist` y permiso para crearlo. Una colisión de hash solo añade espera. Solo la violación `23P01` de esta restricción se traduce a `409`.

</details>

<details>
<summary><strong>4. Outbox · ¿Por qué deduplicar por evento?</strong></summary>

**Contexto.** Tras publicar, la API podría caer antes de registrar la confirmación del broker. **Decisión.** Guardar reserva y Outbox juntas y deduplicar por `EventId` en [el destino](src/Bookings.Notifications.Worker/Persistence/NotificationStore.cs).

**Alternativas.** Publicar directamente o incorporar una biblioteca de Outbox. **Consecuencia.** La notificación es eventual y puede repetirse la entrega, no la fila. Deduplicar por reserva descartaría su cancelación legítima.

</details>

<details>
<summary><strong>5. Frontend · ¿Por qué Angular y una tabla genérica?</strong></summary>

**Contexto.** La variante estaba abierta. **Decisión.** Elegí Angular standalone por familiaridad con sus formularios tipados y la proyección de plantillas. [GenericTable](web/src/app/shared/generic-table/) recibe cabecera, filas y clave. Emite el elemento por clic o Enter; la vista decide la navegación.

**Alternativas.** React o una tabla específica de reservas. **Consecuencia.** Hay más marcado y pruebas propias, pero la tabla no depende del dominio ni del router. Signals y RxJS bastan para el estado de las vistas.

</details>

## Documentación

- [Contrato HTTP y eventos V1](docs/contract.md): peticiones, respuestas, errores y fechas.
- [Guía de arquitectura](docs/architecture/README.md): dependencias, CQRS, estados, topología y diagnóstico con Jaeger. [Diseños de Archify](docs/architecture/README.md#diagramas-editables).
- [Matriz de cumplimiento CA1–CA12](docs/cumplimiento.md): escenarios, resultados, límites de la verificación y enlaces a las pruebas.

## Qué haría con más tiempo

Mediría la antigüedad de los eventos pendientes y alertaría si crece la DLQ. Antes de añadir réplicas, probaría la coordinación entre publicadores y la distribución de avisos SignalR. Hoy se supone una instancia de API y un Worker, sin orden global de eventos.

## Uso de IA

Utilicé OpenAI Codex para analizar el enunciado, implementar y revisar código, preparar pruebas y documentación y automatizar la demo con Playwright y FFmpeg. El vídeo usa datos ficticios y resultados locales. La aplicación está pensada para uso local, sin autenticación ni envío real de correos.
