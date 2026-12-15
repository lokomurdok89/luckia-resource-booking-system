# Contrato de reservas

Base `/api/bookings`. JSON camelCase, fechas ISO 8601 con offset (Z válido), persistencia UTC.
Se propaga `X-Correlation-Id`; si falta, la API lo genera. ID de reserva UUID.
Recurso: texto no vacío, coincidencia exacta tras recortar. Nombre 1–100 caracteres sin espacios exteriores y email válido.

- POST con resourceId, customer, start y end → 201, Location y reserva Pending.
- GET con resourceId, from, to opcionales (intersección semiabierta, extremos abiertos permitidos, from < to si se dan ambos), page (1 en adelante), pageSize (1–100, defecto 10), sort (start por defecto o -start, desempate por id) → 200 `{"items":[],"page":1,"pageSize":10,"totalCount":0}`.
- GET /{id} → 200 y reserva o 404 booking.not_found.
- POST /{id}/confirm sin cuerpo → 200 y reserva, 404, 409 o 422.
- POST /{id}/cancel con `{"reason":"Cambio de planes"}`, {} o sin cuerpo → 200 y reserva, 404 o 422.

Ejemplo de reserva (para crear, enviar solo los cuatro campos de entrada con fechas futuras):

```json
{"id":"6c171ffc-690a-4876-b279-27aa5dcaa51c","resourceId":"Room-A","customer":{"name":"Demo","email":"demo@example.org"},"start":"2035-01-02T10:00:00Z","end":"2035-01-02T11:00:00Z","status":"Pending","createdAt":"2035-01-01T08:00:00Z","confirmedAt":null,"cancelledAt":null}
```

Estados: Pending, Confirmed, Cancelled. Errores ProblemDetails, ejemplos abreviados:

```json
{"status":400,"code":"validation.failed","title":"Datos no válidos","errors":{"start":["Debe ser futura."],"customer.email":["Email no válido."]}}
{"status":409,"code":"booking.overlap","title":"El recurso ya está reservado."}
{"status":422,"code":"booking.invalid_transition","title":"Transición no permitida."}
```

Otros campos de errors: resourceId, customer.name, end, from, to, page, pageSize, sort.
Eventos JSON BookingConfirmedV1 y BookingCancelledV1: eventId y bookingId (UUID), occurredAtUtc, correlationId (texto), resourceId, start, end, customerEmail y, solo para cancelación, reason (texto opcional). Un reintento conserva el mismo eventId.

## Actualización en vivo

Hub SignalR en `/api/hubs/bookings`. Evento del servidor: `BookingChanged(id: string)`, UUID con guiones. Crear, confirmar o cancelar con éxito genera un aviso después del commit, sin datos del cliente. No hay métodos de escritura del cliente en el hub. El listado vuelve a ejecutar su consulta; el detalle solo escucha el ID activo. Al establecer o recuperar la conexión se vuelve a leer el estado. No se promete entrega de cada aviso ni reproducción del historial.

El origen WebSocket de navegador debe coincidir con `Cors:Origin`. En desarrollo se acepta también el equivalente `localhost` ↔ `127.0.0.1` con el mismo esquema y puerto. Otros orígenes reciben 403. Un cliente sin `Origin` puede conectar: esta política no autentica usuarios. El proxy reenvía la negociación y el upgrade.

## Contexto distribuido

La API conserva el contexto W3C del comando en las columnas opcionales `trace_parent` y `trace_state` de Outbox. Al publicar, el span productor sigue al span HTTP y su contexto viaja en cabeceras AMQP `traceparent` y, cuando procede, `tracestate`. El Worker inicia el span consumidor. Las filas anteriores sin contexto siguen siendo publicables. Ni el Trace ID ni `X-Correlation-Id` sustituyen a `EventId` como clave de deduplicación. La publicación no espera a Jaeger.
