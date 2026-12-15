import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { catchError, map, of, startWith, Subject, switchMap, tap } from 'rxjs';
import { Booking, BookingFilters, BookingPage, BookingSort, statusLabel } from '../data/bookings';
import { BookingsApi } from '../data/bookings-api';
import { ApiProblem } from '../data/problem';
import { GenericTable, TableRow } from '../shared/generic-table';
import { localDateInput, localDateToIso } from './local-date';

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
  private readonly reload = new Subject<void>();

  protected readonly state = signal<ListState>({ kind: 'loading' });
  protected readonly filterProblem = signal('');
  protected readonly form = inject(FormBuilder).nonNullable.group({
    resourceId: '',
    from: '',
    to: '',
    sort: 'start' as BookingSort,
    pageSize: 10
  });
  protected readonly labels = statusLabel;
  protected readonly bookingKey = (booking: Booking) => booking.id;
  protected readonly pageSizes = [10, 25, 50];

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
      switchMap(filters => this.reload.pipe(
        startWith(undefined),
        switchMap(() => this.api.list(filters).pipe(
          map((page): ListState => ({ kind: 'loaded', page })),
          startWith<ListState>({ kind: 'loading' }),
          catchError((problem: ApiProblem) => of<ListState>({ kind: 'error', problem }))
        ))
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
      sort: values.sort === 'start' ? null : values.sort,
      pageSize: values.pageSize === 10 ? null : values.pageSize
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
      queryParams: { page: page === 1 ? null : page },
      queryParamsHandling: 'merge'
    });
  }

  protected retry(): void {
    this.reload.next();
  }

  protected open(booking: Booking): void {
    void this.router.navigate(['/bookings', booking.id]);
  }
}

function readFilters(params: ParamMap): BookingFilters {
  return {
    resourceId: params.get('resourceId') ?? '',
    from: params.get('from') ?? '',
    to: params.get('to') ?? '',
    sort: params.get('sort') === '-start' ? '-start' : 'start',
    page: positiveInt(params.get('page'), 1, 2_147_483_647),
    pageSize: positiveInt(params.get('pageSize'), 10, 100)
  };
}

function positiveInt(value: string | null, fallback: number, max: number): number {
  const number = Number(value);
  return Number.isInteger(number) && number >= 1 && number <= max ? number : fallback;
}
