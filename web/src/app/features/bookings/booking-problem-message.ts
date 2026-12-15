import { ApiProblem } from '../../core/http/api-problem';

const messages: Readonly<Partial<Record<string, string>>> = {
  'validation.failed': 'Revisa los datos introducidos.',
  'booking.overlap': 'El recurso ya tiene una reserva confirmada que coincide con este horario.',
  'booking.invalid_transition': 'La reserva ya no permite esta operación. Recarga el detalle para consultar su estado.',
  'booking.not_found': 'No encontramos esta reserva.',
  'booking.concurrent_update': 'La reserva cambió. Recarga el detalle e inténtalo de nuevo.',
  'booking.start_in_past': 'El inicio debe estar en el futuro.'
};

export function bookingProblemMessage(problem: ApiProblem): string {
  if (Object.hasOwn(messages, problem.code)) return messages[problem.code] ?? problem.message;
  return problem.status === 404 ? 'No encontramos esta reserva.' : problem.message;
}
