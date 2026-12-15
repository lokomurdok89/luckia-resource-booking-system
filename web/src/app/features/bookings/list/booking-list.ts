import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, inject, Injector, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { catchError, map, merge, of, startWith, Subject, switchMap, tap } from 'rxjs';
import { ApiProblem } from '../../../core/http/api-problem';
import { GenericTable } from '../../../shared/generic-table/generic-table';
import { TableRow } from '../../../shared/generic-table/table-row';
import { BackgroundBookingRefresh } from '../background-booking-refresh';
import { bookingProblemMessage } from '../booking-problem-message';
import { statusLabel } from '../booking-status-label';
import { BookingUpdates } from '../booking-updates';
import { BookingsApi } from '../bookings-api';
import { localDateInput, localDateToIso } from '../local-date';
import { Booking } from '../models/booking';
import { BookingFilters } from '../models/booking-filters';
import { BookingPage } from '../models/booking-page';
import { preserveResultFocus } from '../preserve-result-focus';

const FIRST_PAGE = 1;
const DEFAULT_FILTERS: Omit<BookingFilters, 'page'> = {
  resourceId: '',
  from: '',
  to: '',
  sort: 'start',
  pageSize: 10
};

type ListState =
  | { kind: 'loading' }
  | { kind: 'loaded'; page: BookingPage }
  | { kind: 'error'; problem: ApiProblem };

@Component({
  selector: 'app-booking-list',
  imports: [DatePipe, GenericTable, ReactiveFormsModule, RouterLink, TableRow],
  templateUrl: './booking-list.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BookingList {
  private readonly api = inject(BookingsApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly resultsHeading = viewChild<ElementRef<HTMLElement>>('resultsHeading');
  private readonly updates = inject(BookingUpdates);
  private readonly reload = new Subject<'foreground' | 'background'>();

  protected readonly state = signal<ListState>({ kind: 'loading' });
  protected readonly background = new BackgroundBookingRefresh();
  protected readonly filterProblem = signal('');
  protected readonly form = inject(FormBuilder).nonNullable.group(DEFAULT_FILTERS);
  protected readonly labels = statusLabel;
  protected readonly problemMessage = bookingProblemMessage;
  protected readonly bookingKey = (booking: Booking) => booking.id;
  protected readonly pageSizes = [DEFAULT_FILTERS.pageSize, 25, 50];

  constructor() {
    this.route.queryParamMap.pipe(
      map(readFilters),
      tap(filters => {
        this.filterProblem.set('');
        this.form.setValue({
          resourceId: filters.resourceId,
          sort: filters.sort,
          pageSize: filters.pageSize,
          from: localDateInput(filters.from),
          to: localDateInput(filters.to)
        });
      }),
      switchMap(filters => merge(
        this.reload,
        this.updates.changes$.pipe(map(() => 'background' as const))
      ).pipe(
        startWith('foreground' as const),
        switchMap(mode => {
          if (mode === 'foreground') this.background.clear();
          const request = this.api.list(filters);
          const read = mode === 'background' && this.state().kind === 'loaded'
            ? this.background.read(request, () => preserveResultFocus(
              this.host.nativeElement, this.resultsHeading()?.nativeElement, this.injector
            ))
            : request;
          const result = read.pipe(
            map((page): ListState => ({ kind: 'loaded', page })),
            catchError((problem: ApiProblem) => of<ListState>({ kind: 'error', problem }))
          );
          return mode === 'foreground' ? result.pipe(startWith<ListState>({ kind: 'loading' })) : result;
        })
      )),
      takeUntilDestroyed()
    ).subscribe(state => this.state.set(state));
  }

  protected apply(): void {
    const values = this.form.getRawValue();
    const from = values.from ? localDateToIso(values.from) : '';
    const to = values.to ? localDateToIso(values.to) : '';
    if (from === null || to === null || (from && to && from >= to)) {
      this.filterProblem.set('Introduce un rango válido: Desde debe ser anterior a Hasta.');
      return;
    }

    this.filterProblem.set('');
    const queryParams = {
      resourceId: values.resourceId.trim() || null,
      from: from || null,
      to: to || null,
      sort: values.sort === DEFAULT_FILTERS.sort ? null : values.sort,
      pageSize: values.pageSize === DEFAULT_FILTERS.pageSize ? null : values.pageSize
    };
    void this.router.navigate([], { relativeTo: this.route, queryParams });
  }

  protected reset(): void {
    this.form.reset();
    this.apply();
  }

  protected changePage(page: number, resultsHeading: HTMLElement): void {
    resultsHeading.focus();
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { page: page === FIRST_PAGE ? null : page },
      queryParamsHandling: 'merge'
    });
  }

  protected retry(): void {
    this.reload.next('foreground');
  }

  protected retryBackground(): void {
    if (!this.background.pending()) this.reload.next('background');
  }

  protected open(booking: Booking): void {
    void this.router.navigate(['/bookings', booking.id]);
  }
}

function readFilters(params: ParamMap): BookingFilters {
  return {
    resourceId: params.get('resourceId') ?? DEFAULT_FILTERS.resourceId,
    from: params.get('from') ?? DEFAULT_FILTERS.from,
    to: params.get('to') ?? DEFAULT_FILTERS.to,
    sort: params.get('sort') === '-start' ? '-start' : DEFAULT_FILTERS.sort,
    page: positiveInt(params.get('page'), FIRST_PAGE, 2_147_483_647),
    pageSize: positiveInt(params.get('pageSize'), DEFAULT_FILTERS.pageSize, 100)
  };
}

function positiveInt(value: string | null, fallback: number, max: number): number {
  const number = Number(value);
  return Number.isInteger(number) && number >= 1 && number <= max ? number : fallback;
}
