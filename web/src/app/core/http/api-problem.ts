export class ApiProblem extends Error {
  constructor(
    readonly status: number | null,
    readonly code = '',
    readonly fields: Partial<Record<string, string[]>> = {}
  ) {
    super(status === 0
      ? 'No hay conexión con el servicio. Inténtalo de nuevo.'
      : 'La solicitud no se pudo completar.');
  }
}
