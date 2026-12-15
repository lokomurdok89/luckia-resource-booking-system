import { signal } from '@angular/core';
import { catchError, defer, EMPTY, finalize, Observable, retry, tap, throwError, timeout, TimeoutError, timer } from 'rxjs';
import { ApiProblem } from '../../core/http/api-problem';

const retryDelayMs = 750;
const readTimeoutMs = 5_000;

export class BackgroundBookingRefresh {
  private readonly pendingState = signal(false);
  private readonly staleState = signal(false);
  readonly pending = this.pendingState.asReadonly();
  readonly stale = this.staleState.asReadonly();

  clear(): void {
    this.staleState.set(false);
  }

  read<T>(request: Observable<T>, beforeRender: () => void): Observable<T> {
    return defer(() => {
      this.pendingState.set(true);
      return request.pipe(
        timeout({ first: readTimeoutMs }),
        retry({
          count: 1,
          delay: (error: unknown) => isTransient(error) ? timer(retryDelayMs) : throwError(() => error)
        }),
        tap(() => {
          beforeRender();
          this.clear();
        }),
        catchError(() => {
          this.staleState.set(true);
          return EMPTY;
        }),
        finalize(() => this.pendingState.set(false))
      );
    });
  }
}

function isTransient(error: unknown): boolean {
  if (error instanceof TimeoutError) return true;
  if (!(error instanceof ApiProblem) || error.status === null) return false;
  return error.status === 0 || error.status === 408 || error.status >= 500;
}
