# Luckia · Matriz de cumplimiento

Las capturas del [resumen de 1:15](../README.md#demostración) corresponden a **bc9947b**. El cierre recoge las 60 pruebas verificadas en **8696dd0**. [Arranque](../README.md#arranque) · [Pruebas](../README.md#pruebas) · [Contrato](contract.md).

**Cómo leer la evidencia:** «prueba» significa que se ejecutó la suite o el escenario indicado; «inspección» identifica código o documentación revisados sin atribuirles una prueba específica. Las marcas de tiempo corresponden al resumen. La [ejecución #2 de GitHub Actions](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/runs/49650912419) de `9f4ba51` completó las **60 pruebas**, la traza distribuida y el ensayo de resiliencia.

## Ejecución local

| Comprobación | Resultado | Cómo repetir |
| --- | --- | --- |
| .NET Release | 38/38: dominio 11, aplicación 5, arquitectura 6, integración 16. Build sin errores ni advertencias. | `dotnet build Bookings.sln -c Release` y `node scripts/test.mjs -c Release --no-build` |
| Angular | Build de producción y 18/18 pruebas con Chrome Headless | `npm --prefix web ci`, `npm --prefix web run build`, `npm --prefix web test` |
| Navegador | 4/4 Playwright con Chrome y la API real en Compose. | [Preparar navegador](../README.md#pruebas) y `node scripts/e2e.mjs` |
| Telemetría | Jaeger devolvió un árbol conectado HTTP → productor → consumidor de dos servicios. También se observó tras recuperar el broker. | [Comprobación automática](../scripts/e2e.mjs) y resumen 01:01 |
| Resiliencia | HTTP 200 con un evento pendiente. Tras recuperar RabbitMQ se publicó y persistió. El duplicado dejó una sola fila. JSON inválido, V1 incompleto y fallo de persistencia acabaron en DLQ; el último tras tres intentos. Se recuperó PostgreSQL. | [Ensayo aislado](../scripts/verify-messaging.mjs) superado en local con la corrección de `0adea30`. |
| Rechazo de publicación | Una ruta sin enlace deja pendientes dos eventos de esa reserva; otra avanza. Tras corregir la ruta y adelantar el reloj de prueba, se reciben ambos en orden sin reiniciar la API. | [OutboxRejectionTests](../tests/Bookings.Api.IntegrationTests/Messaging/OutboxRejectionTests.cs) con PostgreSQL y RabbitMQ reales. |
| Entrega limpia | En **bc9947b**: seis servicios; tres semillas futuras con los mismos IDs tras reiniciar la API. Swagger con 5 operaciones, preflight CORS y health correctos. | Exportación `git archive`, sin `.env` ni artefactos de build, e instrucciones del [README](../README.md#arranque) con puertos y volúmenes independientes. |
| Pipeline | RabbitMQ y PostgreSQL se recuperan con `up --no-deps --no-recreate --wait --wait-timeout 150`, sin omitir sus controles de salud. | [Workflow](../.github/workflows/ci.yml) · [Ejecuciones por revisión](https://github.com/lokomurdok89/luckia-resource-booking-system/actions/workflows/ci.yml) |

En `0adea30` se repitieron las 60 pruebas y el ensayo de resiliencia. Docker agotó sus subredes automáticas. La ejecución final de Playwright usó una subred privada explícita para `luckia-e2e`, sin alterar los tiempos de espera ni las comprobaciones. La exportación limpia de `bc9947b` se hizo en el mismo equipo, no en una reinstalación del sistema operativo.

## Cuándo se ejecuta CI

El [workflow](../.github/workflows/ci.yml) filtra por rutas. Se evalúa el conjunto de cambios del push de rama o de la PR, no solo su último commit.

| Cambio o evento | Resultado esperado |
| --- | --- |
| Solo `README.md`, solo `docs/**` o ambas rutas | No se inicia el workflow. |
| Código, pruebas, scripts, Compose, dependencias o el propio workflow | Compilación y verificación completas. |
| Documentación y cualquier ruta no excluida, incluso `web/README.md` | Verificación completa. |
| Nueva ejecución automática del mismo evento y la misma rama o PR | Sustituye a la anterior de ese grupo. El push y la PR no se cancelan mutuamente. |
| `workflow_dispatch` | Verificación completa e independiente. |

CI #2 acredita la suite anterior al filtro. El cambio de disparadores se comprobó localmente con `actionlint` y 54 combinaciones de evento y rutas; falta observarlo en GitHub. Si se exige el check de CI para integrar cambios, habrá que mover el filtro al interior del workflow para que una PR documental también publique un resultado.

## §§1–3 · Objetivo, alcance y dominio

| ID | Evidencia verificable |
| --- | --- |
| §1 | SPA Angular standalone y API .NET 8; [solución](../Bookings.sln), [cliente](../web/src/app/features/bookings/bookings-api.ts), [Compose](../docker-compose.yml). No se incluye autenticación, correo real, i18n ni nube. |
| F1 | [Creación](../src/Bookings.Application/Features/Bookings/CreateBooking/) y [formulario](../web/src/app/features/bookings/form/). Pruebas CA1 y CA6. |
| F2 | [Criterios y validador](../src/Bookings.Application/Features/Bookings/GetBookings/) y [lector](../src/Bookings.Infrastructure/Persistence/Repositories/BookingReadStore.cs). Intersección, orden por inicio e ID y paginación en SQL. CA9. |
| F3 | [Confirmación](../src/Bookings.Application/Features/Bookings/ConfirmBooking/). Pruebas CA2–4 y B4. |
| F4 | [Cancelación](../src/Bookings.Application/Features/Bookings/CancelBooking/) desde Pending o Confirmed; motivo opcional y estado terminal. [Prueba de dominio](../tests/Bookings.Domain.Tests/Entities/BookingTests.cs) y CA5. |
| F5 | [Rutas](../web/src/main.ts) y [detalle](../web/src/app/features/bookings/detail/). Rango local, cliente, badge, timestamps y acciones por estado. CA7–8. |
| F6 | [Publicador](../src/Bookings.Infrastructure/Messaging/OutboxPublisher.cs) y [consumidor independiente](../src/Bookings.Notifications.Worker/Messaging/NotificationsConsumer.cs). Log estructurado e inserción de confirmación y cancelación. |
| Estados y errores | [Booking](../src/Bookings.Domain/Entities/Booking.cs) solo cambia por Create, Confirm o Cancel. [Excepciones tipadas](../src/Bookings.Domain/Exceptions/). Pruebas de transición terminal, precedencia del estado inválido y ausencia de evento si hay conflicto. |
| Fechas y cliente | [Objetos de valor](../src/Bookings.Domain/ValueObjects/), [validación](../src/Bookings.Application/Features/Bookings/CreateBooking/CreateBookingValidator.cs) y [conversión HTTP](../src/Bookings.Api/Serialization/OffsetDateJsonConverter.cs). Nombre 1–100, correo válido, reloj inyectado, inicio futuro, fin posterior y offset requerido. [Pruebas de rangos](../tests/Bookings.Domain.Tests/ValueObjects/DateRangeTests.cs) y [HTTP](../tests/Bookings.Api.IntegrationTests/Http/BookingsHttpTests.cs) comprueban UTC y extremos. |
| Solape | [Specification](../src/Bookings.Domain/Specifications/ConfirmedOverlappingBookingSpec.cs) y [pruebas](../tests/Bookings.Domain.Tests/Specifications/ConfirmedOverlappingBookingSpecTests.cs). Solo otra Confirmed del mismo recurso; intervalos semiabiertos, sin bloquear Pending ni franjas adyacentes. |

## §§4–9 · Arquitectura, mensajería, API, frontal y pruebas

| Requisito | Evidencia y control |
| --- | --- |
| §4 · Hexagonal | [Pruebas de dependencias](../tests/Bookings.Architecture.Tests/HexagonalDependenciesTests.cs) sobre seis proyectos. Domain y Contracts independientes; Application solo referencia Domain; Infrastructure implementa puertos; API compone; Worker solo referencia Contracts. [Migraciones](../src/Bookings.Infrastructure/Persistence/Migrations/) y [paridad EF](../tests/Bookings.Api.IntegrationTests/Persistence/BookingSchemaTests.cs). |
| §5.1 · DDD | Inspección de [Booking](../src/Bookings.Domain/Entities/Booking.cs), BookingId, ResourceId, Customer, Email y DateRange. Sin setters públicos ni referencia de dominio al broker. Pruebas de [dominio](../tests/Bookings.Domain.Tests/). |
| §5.2 · Specification | [Repositorio](../src/Bookings.Infrastructure/Persistence/Repositories/BookingRepository.cs): `AnyAsync(spec.ToExpression())`, sin cargar la colección. Listado por criterios GetBookingsQuery. Ejecutado en PostgreSQL, CA3 y CA9. |
| §5.3 · CQRS | [Tres comandos, dos consultas y handlers](../src/Bookings.Application/Features/Bookings/) con MediatR. [Behaviors](../src/Bookings.Application/Behaviors/) de log y FluentValidation. [ConfirmBookingHandler](../tests/Bookings.Application.Tests/Features/ConfirmBookingHandlerTests.cs) con/sin conflicto y [ValidationBehavior](../tests/Bookings.Application.Tests/Behaviors/ValidationBehaviorTests.cs). Lecturas devuelven DTO. |
| §5.4 · Repository/UoW | [Puertos](../src/Bookings.Application/Abstractions/Persistence/) sin IQueryable público. [UoW](../src/Bookings.Infrastructure/Persistence/Services/BookingUnitOfWork.cs): un commit, bloqueo por recurso y traducción de la exclusión específica. FOR UPDATE serializa un mismo ID. B4. |
| §§6.1–2 · Eventos | [Eventos internos](../src/Bookings.Domain/Events/) despachados por UoW. [Handler de aplicación](../src/Bookings.Application/Features/Bookings/Events/BookingDomainEventHandler.cs) pasa los datos al puerto; [adaptador](../src/Bookings.Infrastructure/Messaging/BookingEventOutbox.cs) crea los [V1](../src/Bookings.Contracts/) sin dependencia Application → Contracts. Creación no se publica. Confirmación y cancelación con motivo observadas en RabbitMQ por [WAF](../tests/Bookings.Api.IntegrationTests/Http/BookingsHttpTests.cs). |
| §§6.3–4 · Fiabilidad | [Outbox y publicación](../src/Bookings.Infrastructure/Messaging/), [topología](../src/Bookings.Messaging/BookingTopology.cs), [persistencia del Worker](../src/Bookings.Notifications.Worker/Persistence/NotificationStore.cs). Confirmación del broker antes de marcar; ACK después de persistir. CA10–11 y DLQ. |
| §7 · REST | [Controlador](../src/Bookings.Api/Controllers/BookingsController.cs) y [contrato](contract.md): POST 201 + Location, GET paginado y por ID, POST confirm y cancel. [ProblemDetails](../src/Bookings.Api/Errors/ApiProblems.cs) con code y errors; pruebas 400/404/409/422. [Correlación](../src/Bookings.Api/Middleware/CorrelationMiddleware.cs) hasta mensaje y log. [Health](../src/Bookings.Api/Health/), Swagger y CORS comprobados en arranque limpio. |
| §8.1 · SPA | [TypeScript estricto](../web/tsconfig.json), [base configurable](../web/src/app/core/config/api-base.ts), [interceptor](../web/src/app/core/http/problem.interceptor.ts), cliente tipado y [vistas](../web/src/app/features/bookings/). Inspección de carga, errores, vacío y formularios; [regresión de componentes](../web/src/app/features/bookings/bookings.spec.ts). |
| §§8.2–3 · Angular | [GenericTable](../web/src/app/shared/generic-table/) independiente del dominio, cabecera y filas proyectadas. [Pruebas propias](../web/src/app/shared/generic-table/generic-table.spec.ts) de vacío, carga, clic y Enter. Angular Router, HttpClient, RxJS, signals y Reactive Forms tipados. CA6–9. |
| §9 · Testing obligatorio | Suites de dominio, aplicación, integración WebApplicationFactory y GenericTable anteriores. [BrokerObserver](../tests/Bookings.Api.IntegrationTests/Messaging/BrokerObserver.cs) lee mensajes del RabbitMQ real del proyecto Compose de pruebas; no se infiere publicación solo por Outbox. |

## §10 · Criterios de aceptación

Las referencias E2E corresponden al [recorrido funcional](../web/e2e/bookings-workflow.spec.ts) y WAF a las [pruebas HTTP](../tests/Bookings.Api.IntegrationTests/Http/BookingsHttpTests.cs). Los escenarios CA1–CA11 tienen evidencia local en la ronda actual. Para CA12 se distingue la revisión utilizada.

| ID | Resultado observado | Evidencia |
| --- | --- | --- |
| CA1 | 201, Location, Pending y aparición en listado | E2E alta y [fixture](../web/e2e/bookings-fixture.ts) |
| CA2 | 200 Confirmed, BookingConfirmedV1 publicado y notificación persistida | WAF, [Worker](../scripts/verify-messaging.mjs) y resumen 00:53 |
| CA3 | 10:30–11:30 contra 10:00–11:00: 409 booking.overlap, Pending y sin Outbox de la perdedora | WAF y resumen 00:04 |
| CA4 | 11:00–12:00 se confirma después de 10:00–11:00 | WAF y E2E solape/adyacencia |
| CA5 | Cancelar de nuevo: 422 booking.invalid_transition, permanece Cancelled | [E2E con una segunda petición de cancelación](../web/e2e/bookings-workflow.spec.ts) |
| CA6 | El formulario valida inicio y fin localmente. La API devuelve 400 con errores por campo y el formulario los vincula a cada control mediante `aria-describedby`. | WAF y [Playwright](../web/e2e/bookings-workflow.spec.ts). Para probar la respuesta del servidor sin que bloquee el envío la validación local, se desfasa el reloj del navegador y se altera solo `end` en el POST saliente. La API real genera ambos errores; el alta posterior se envía sin alterar. |
| CA7 | Cabecera, filas y vacío. La tabla emite el elemento con clic o Enter. | Karma: renderizado y emisión. Playwright: navegación con Enter y API real. |
| CA8 | Detalle muestra conflicto y conserva Pending | E2E y prueba de componente |
| CA9 | Intersección por rango y recurso, dos órdenes, páginas y recarga con URL intacta | WAF y [E2E de filtros y paginación](../web/e2e/bookings-workflow.spec.ts) |
| CA10 | Confirmación 200 con el broker detenido; fila pendiente y entrega tras restaurar | [Ensayo](../scripts/verify-messaging.mjs) y resumen 00:41 |
| CA11 | Mismo EventId reinyectado y consumido de nuevo; una sola notificación | Mismo ensayo: comprueba log de duplicado y conteo SQL |
| CA12 | En `bc9947b` se comprobó la exportación limpia. En `8696dd0` se actualizó la instalación conservando los volúmenes y se repitió E2E. | [Semilla](../src/Bookings.Infrastructure/Persistence/Seeders/BookingDemoSeeder.cs). Falta repetir el arranque de esta revisión en otra máquina limpia. |

## §§11–13 · Entrega, bonus y evaluación

| Bonus | Estado y evidencia |
| --- | --- |
| B1 · SignalR | Verificado. [Hub](../src/Bookings.Api/Realtime/), [cliente](../web/src/app/features/bookings/booking-updates.ts), [dos pestañas](../web/e2e/bookings-live.spec.ts), [pruebas de envío y origen](../tests/Bookings.Api.IntegrationTests/Realtime/) y [reconexión](../web/src/app/features/bookings/booking-updates.spec.ts). [Pruebas de recuperación de lectura](../web/src/app/features/bookings/bookings.spec.ts): un reintento transitorio, aviso, datos y borrador conservados, sin repetir el POST. En un ensayo adicional con Chrome sobre **bc9947b** se detuvo y arrancó la API de la copia limpia: dos handshakes, un cierre de socket, una única navegación y cambio a Confirmed tras reconectar. |
| B2 · Arquitectura | Verificado. NetArchTest y lista de referencias permitidas aplicada a ensamblados y ProjectReference, incluso sin uso. Véase §4. |
| B3 · OpenTelemetry | Verificado. [Contexto AMQP](../src/Bookings.Messaging/BookingTracing.cs), [WAF hasta el broker](../tests/Bookings.Api.IntegrationTests/Messaging/OutboxTracingTests.cs), [Jaeger hasta el Worker](../scripts/e2e.mjs). |
| B4 · Concurrencia | Verificado. [Tres pruebas](../tests/Bookings.Api.IntegrationTests/Persistence/BookingConcurrencyTests.cs): barrera tras la consulta de solape, bloqueo de recurso y mismo ID. Dos IDs incompatibles: 200/409, una Confirmed con evento y una Pending sin evento. Resumen 00:29. |
| B5 · CI y E2E | [GitHub Actions](../.github/workflows/ci.yml) compila y ejecuta las suites. [Playwright](../web/e2e/) pasó las cuatro pruebas en local y en GitHub. La comprobación adicional de recuperación, duplicados y DLQ también pasó en CI #2. |

**§11.** [README](../README.md): variante Angular, comandos, semillas, estructura, dos diagramas Mermaid, topología, declaración de IA, límites y mejoras. [Cinco mini-ADR](../README.md#decisiones): validación, mediador, solape, Outbox y tabla. [Compose](../docker-compose.yml) incluye consola, API, Worker, web y Jaeger. Historial incremental consultable con `git log --oneline`. Para consultar el repositorio privado y sus ejecuciones se necesita acceso en GitHub.

**Comprobaciones complementarias.** Con un UUID inexistente, detalle, confirmación y cancelación devolvieron 404 con `booking.not_found`. Revisión independiente de backend y Angular: se corrigieron la política de origen del hub, la revisión de referencias no usadas y el refresco de enlaces con UUID compacto. Ambos bloques se revalidaron sin hallazgos bloqueantes. Las auditorías de NuGet y `npm audit --omit=dev` no informaron vulnerabilidades conocidas. En el árbol completo de npm permanecen 17 alertas moderadas y 1 alta de desarrollo; no se forzaron actualizaciones incompatibles.

**§13.** El dominio y arquitectura (25 %) se contrastan en §§3–5 y B2; aplicación (20 %) en §§5.2–5.4 y B4; eventos (20 %) en §6 y B3; frontal (15 %) en §8 y B1; pruebas (10 %) en §9 y B5; documentación y experiencia de desarrollo (10 %) en §§10–11. Son pesos de evaluación, no una autoevaluación de la nota.
