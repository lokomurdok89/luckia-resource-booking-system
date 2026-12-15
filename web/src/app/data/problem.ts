import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';

const messages: Readonly<Record<string, string>> = {
  'validation.failed': 'Revisa los datos introducidos.',
  'booking.overlap': 'El recurso ya tiene una reserva confirmada que coincide con este horario.',
  'booking.invalid_transition': 'La reserva ya no permite esta operación. Recarga el detalle para consultar su estado.',
  'booking.not_found': 'No encontramos esta reserva.',
  'booking.concurrent_update': 'La reserva cambió. Recarga el detalle e inténtalo de nuevo.',
  'booking.start_in_past': 'El inicio debe estar en el futuro.'
};

export class ApiProblem extends Error {
  constructor(message: string, readonly fields: Partial<Record<string, string[]>> = {}) {
    super(message);
  }
}

export const problemInterceptor: HttpInterceptorFn = (request, next) => next(request).pipe(
  catchError((error: unknown) => throwError(() => normalize(error)))
);

function normalize(error: unknown): ApiProblem {
  if (!(error instanceof HttpErrorResponse)) return new ApiProblem('La solicitud no se pudo completar.');
  if (error.status === 0) return new ApiProblem('No hay conexión con el servicio. Inténtalo de nuevo.');
  const body: unknown = error.error;
  const problem = record(body);
  const code = typeof problem?.['code'] === 'string' ? problem['code'] : '';
  const fields = Object.fromEntries(
    Object.entries(record(problem?.['errors']) ?? {}).filter(
      (field): field is [string, string[]] =>
        Array.isArray(field[1]) && field[1].every(value => typeof value === 'string')
    )
  );
  const message = Object.hasOwn(messages, code) ? messages[code] :
    error.status === 404 ? 'No encontramos esta reserva.' : 'La solicitud no se pudo completar.';
  return new ApiProblem(message, fields);
}

function record(value: unknown): Record<string, unknown> | undefined {
  return typeof value === 'object' && value !== null ? value as Record<string, unknown> : undefined;
}
