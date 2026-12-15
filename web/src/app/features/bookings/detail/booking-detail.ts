import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, filter, finalize, map, of, startWith, Subject, switchMap, takeUntil, tap } from 'rxjs';
import { ApiProblem } from '../../../core/http/api-problem';
import { bookingProblemMessage } from '../booking-problem-message';
import { statusLabel } from '../booking-status-label';
import { BookingsApi } from '../bookings-api';
import { Booking } from '../models/booking';

type DetailState =
  | { kind: 'loading' }
  | { kind: 'loaded'; booking: Booking }
  | { kind: 'error'; problem: ApiProblem };

@Component({
  selector: 'app-booking-detail',
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './booking-detail.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BookingDetail {
  private readonly api = inject(BookingsApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly reload = new Subject<void>();
  private readonly route = inject(ActivatedRoute);
  private readonly routeId = this.route.paramMap.pipe(
    map(params => params.get('id') ?? ''),
    distinctUntilChanged()
  );

  protected readonly state = signal<DetailState>({ kind: 'loading' });
  protected readonly sending = signal(false);
  protected readonly actionError = signal<ApiProblem | null>(null);
  protected readonly statusMessage = signal('');
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly labels = statusLabel;
  protected readonly problemMessage = bookingProblemMessage;

  constructor() {
    this.routeId.pipe(
      switchMap(id => this.reload.pipe(
        startWith(undefined),
        tap(() => {
          this.actionError.set(null);
          this.statusMessage.set('');
          this.reason.reset();
        }),
        switchMap(() => this.api.get(id).pipe(
          map((booking): DetailState => ({ kind: 'loaded', booking })),
          startWith<DetailState>({ kind: 'loading' }),
          catchError((problem: ApiProblem) => of<DetailState>({ kind: 'error', problem }))
        ))
      )),
      takeUntilDestroyed()
    ).subscribe(state => this.state.set(state));
  }

  protected retry(): void {
    if (!this.sending()) this.reload.next();
  }

  protected update(action: 'confirm' | 'cancel'): void {
    const current = this.state();
    if (this.sending() || current.kind !== 'loaded') return;
    const { id } = current.booking;
    const currentRouteId = this.route.snapshot.paramMap.get('id');

    this.actionError.set(null);
    this.statusMessage.set('');
    this.sending.set(true);
    const request = action === 'confirm' ? this.api.confirm(id) : this.api.cancel(id, this.reason.value.trim());
    request.pipe(
      takeUntil(this.routeId.pipe(filter(nextId => nextId !== currentRouteId))),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.sending.set(false))
    ).subscribe({
      next: booking => {
        this.state.set({ kind: 'loaded', booking });
        this.statusMessage.set(action === 'confirm' ? 'Reserva confirmada.' : 'Reserva cancelada.');
      },
      error: (problem: ApiProblem) => this.actionError.set(problem)
    });
  }
}
