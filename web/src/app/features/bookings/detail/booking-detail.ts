import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, Injector, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, filter, finalize, map, merge, of, startWith, Subject, switchMap, takeUntil, tap } from 'rxjs';
import { ApiProblem } from '../../../core/http/api-problem';
import { BackgroundBookingRefresh } from '../background-booking-refresh';
import { bookingProblemMessage } from '../booking-problem-message';
import { statusLabel } from '../booking-status-label';
import { BookingUpdates } from '../booking-updates';
import { BookingsApi } from '../bookings-api';
import { Booking } from '../models/booking';
import { preserveResultFocus } from '../preserve-result-focus';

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
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('detailHeading');
  private readonly updates = inject(BookingUpdates);
  private readonly reload = new Subject<'foreground' | 'background'>();
  private readonly actionStarts = new Subject<void>();
  private refreshAfterAction = false;
  private readonly route = inject(ActivatedRoute);
  private readonly routeId = this.route.paramMap.pipe(
    map(params => params.get('id') ?? ''),
    distinctUntilChanged()
  );

  protected readonly state = signal<DetailState>({ kind: 'loading' });
  protected readonly background = new BackgroundBookingRefresh();
  protected readonly sending = signal(false);
  protected readonly actionError = signal<ApiProblem | null>(null);
  protected readonly statusMessage = signal('');
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly labels = statusLabel;
  protected readonly problemMessage = bookingProblemMessage;

  constructor() {
    this.routeId.pipe(
      switchMap(id => merge(
        this.reload,
        this.updates.changes$.pipe(
          filter(changedId => {
            if (changedId === null) return true;
            // The API accepts compact GUIDs in the route, but the hub sends hyphenated GUIDs.
            const routeId = id.toLowerCase();
            return routeId === changedId || routeId === changedId.replaceAll('-', '');
          }),
          map(() => 'background' as const)
        )
      ).pipe(
        startWith('foreground' as const),
        filter(mode => {
          if (mode === 'foreground' || !this.sending()) return true;
          this.refreshAfterAction = true;
          return false;
        }),
        tap(mode => {
          if (mode !== 'foreground') return;
          this.background.clear();
          this.refreshAfterAction = false;
          this.actionError.set(null);
          this.statusMessage.set('');
          this.reason.reset();
        }),
        switchMap(mode => {
          const request = this.api.get(id);
          const read = mode === 'background' && this.state().kind === 'loaded'
            ? this.background.read(request, () => preserveResultFocus(
              this.host.nativeElement, this.heading()?.nativeElement, this.injector
            ))
            : request;
          const result = read.pipe(
            map((booking): DetailState => ({ kind: 'loaded', booking })),
            catchError((problem: ApiProblem) => of<DetailState>({ kind: 'error', problem })),
            takeUntil(this.actionStarts.pipe(tap(() => { this.refreshAfterAction = true; })))
          );
          return mode === 'foreground' ? result.pipe(startWith<DetailState>({ kind: 'loading' })) : result;
        })
      )),
      takeUntilDestroyed()
    ).subscribe(state => this.state.set(state));
  }

  protected retry(): void {
    if (!this.sending()) this.reload.next('foreground');
  }

  protected retryBackground(): void {
    if (!this.sending() && !this.background.pending()) this.reload.next('background');
  }

  protected update(action: 'confirm' | 'cancel'): void {
    const current = this.state();
    if (this.sending() || current.kind !== 'loaded') return;
    const { id } = current.booking;
    const currentRouteId = this.route.snapshot.paramMap.get('id');

    this.actionError.set(null);
    this.statusMessage.set('');
    this.sending.set(true);
    this.actionStarts.next();
    const request = action === 'confirm' ? this.api.confirm(id) : this.api.cancel(id, this.reason.value.trim());
    request.pipe(
      takeUntil(this.routeId.pipe(filter(nextId => nextId !== currentRouteId))),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => {
        this.sending.set(false);
        if (this.refreshAfterAction && !this.destroyRef.destroyed && this.route.snapshot.paramMap.get('id') === currentRouteId) {
          this.refreshAfterAction = false;
          this.reload.next('background');
        }
      })
    ).subscribe({
      next: booking => {
        preserveResultFocus(this.host.nativeElement, this.heading()?.nativeElement, this.injector);
        this.background.clear();
        this.state.set({ kind: 'loaded', booking });
        this.statusMessage.set(action === 'confirm' ? 'Reserva confirmada.' : 'Reserva cancelada.');
      },
      error: (problem: ApiProblem) => this.actionError.set(problem)
    });
  }
}
