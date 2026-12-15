import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import { ApiProblem } from './api-problem';

export const problemInterceptor: HttpInterceptorFn = (request, next) => next(request).pipe(
  catchError((error: unknown) => throwError(() => normalize(error)))
);

function normalize(error: unknown): ApiProblem {
  if (!(error instanceof HttpErrorResponse)) return new ApiProblem(null);
  if (error.status === 0) return new ApiProblem(0);
  const body: unknown = error.error;
  const problem = record(body);
  const code = typeof problem?.['code'] === 'string' ? problem['code'] : '';
  const fields = Object.fromEntries(
    Object.entries(record(problem?.['errors']) ?? {}).filter(
      (field): field is [string, string[]] =>
        Array.isArray(field[1]) && field[1].every(value => typeof value === 'string')
    )
  );
  return new ApiProblem(error.status, code, fields);
}

function record(value: unknown): Record<string, unknown> | undefined {
  return typeof value === 'object' && value !== null ? value as Record<string, unknown> : undefined;
}
