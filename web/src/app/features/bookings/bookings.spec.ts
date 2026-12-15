import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { fakeAsync, TestBed, tick } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject } from 'rxjs';
import { API_BASE } from '../../core/config/api-base';
import { problemInterceptor } from '../../core/http/problem.interceptor';
import { BookingUpdates } from './booking-updates';
import { BookingDetail } from './detail/booking-detail';
import { BookingForm } from './form/booking-form';
import { BookingList } from './list/booking-list';
import { localDateInput } from './local-date';
import { Booking } from './models/booking';

const api = '/test-api/bookings';
const sample: Booking = {
  id: '275fa438-8eeb-4233-b91c-845d630059dc',
  resourceId: 'Room-A',
  customer: { name: 'Ejemplo', email: 'demo@example.org' },
  start: '2035-01-02T10:00:00Z',
  end: '2035-01-02T11:00:00Z',
  status: 'Pending',
  createdAt: '2035-01-01T08:00:00Z',
  confirmedAt: null,
  cancelledAt: null
};

describe('Angular bookings routes and HTTP', () => {
  let http: HttpTestingController;
  let changes: Subject<string | null>;

  beforeEach(() => {
    changes = new Subject();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'bookings', component: BookingList },
          { path: 'bookings/new', component: BookingForm },
          { path: 'bookings/:id', component: BookingDetail }
        ]),
        provideHttpClient(withInterceptors([problemInterceptor])),
        provideHttpClientTesting(),
        { provide: BookingUpdates, useValue: { changes$: changes.asObservable() } },
        { provide: API_BASE, useValue: '/test-api' }
      ]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('uses URL filters and pagination on initial load, and opens a row by Enter', async () => {
    const harness = await RouterTestingHarness.create(
      '/bookings?resourceId=Room-A&from=2035-01-02T09%3A00%3A00Z&page=2&sort=-start'
    );
    const request = http.expectOne(req => req.method === 'GET' && req.url === api);
    expect(request.request.params.get('resourceId')).toBe('Room-A');
    expect(request.request.params.get('from')).toBe('2035-01-02T09:00:00Z');
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('sort')).toBe('-start');
    request.flush({ items: [sample], page: 2, pageSize: 10, totalCount: 11 });
    harness.detectChanges();

    const list = harness.routeNativeElement!;
    expect(list.querySelector<HTMLInputElement>('#filter-resource')?.value).toBe('Room-A');
    expect(list.querySelector<HTMLInputElement>('#filter-from')?.value).toBe(localDateInput('2035-01-02T09:00:00Z'));
    list.querySelector('tbody tr')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    await harness.fixture.whenStable();
    http.expectOne(api + '/' + sample.id).flush(sample);
    harness.detectChanges();
    expect(harness.routeNativeElement!.querySelector('h1')?.textContent).toContain('Detalle de reserva');
  });

  it('preserves the Pending booking after the confirm request returns an overlap', async () => {
    const harness = await RouterTestingHarness.create('/bookings/' + sample.id);
    http.expectOne(api + '/' + sample.id).flush(sample);
    harness.detectChanges();

    const view = harness.routeNativeElement!;
    expect(view.querySelector('[data-status]')?.textContent).toContain('Pendiente');
    view.querySelector<HTMLButtonElement>('button.primary')!.click();
    const request = http.expectOne({ url: api + '/' + sample.id + '/confirm', method: 'POST' });
    expect(request.request.body).toBeNull();
    request.flush({ code: 'booking.overlap', status: 409 }, { status: 409, statusText: 'Conflict' });
    harness.detectChanges();
    expect(view.querySelector('[role="alert"]')?.textContent).toContain('coincide con este horario');
    expect(view.querySelector('[data-status]')?.textContent).toContain('Pendiente');
  });

  it('confirms when the detail URL has an uppercase UUID and the API returns lowercase', async () => {
    const routeId = sample.id.toUpperCase();
    const harness = await RouterTestingHarness.create('/bookings/' + routeId);
    http.expectOne(api + '/' + routeId).flush(sample);
    harness.detectChanges();

    const view = harness.routeNativeElement!;
    view.querySelector<HTMLButtonElement>('button.primary')!.click();
    http.expectOne({ url: api + '/' + sample.id + '/confirm', method: 'POST' }).flush({
      ...sample,
      status: 'Confirmed',
      confirmedAt: sample.createdAt
    });
    harness.detectChanges();
    expect(view.querySelector('[data-status]')?.getAttribute('data-status')).toBe('Confirmed');
  });

  it('moves keyboard focus to results before the next page loads', async () => {
    const harness = await RouterTestingHarness.create('/bookings?resourceId=Room-A');
    http.expectOne(req => req.url === api).flush({
      items: [sample], page: 1, pageSize: 10, totalCount: 30
    });
    harness.detectChanges();

    const view = harness.routeNativeElement!;
    const next = view.querySelectorAll<HTMLButtonElement>('.pagination button')[1];
    next.focus();
    expect(document.activeElement).toBe(next);
    next.click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(view.querySelector('.pagination')).toBeNull();
    expect(document.activeElement).toBe(view.querySelector('#results-title'));

    http.expectOne(req => req.url === api && req.params.get('page') === '2' &&
      req.params.get('resourceId') === 'Room-A').flush({
      items: [sample], page: 2, pageSize: 10, totalCount: 30
    });
    harness.detectChanges();
    expect(document.activeElement).toBe(view.querySelector('#results-title'));
  });

  it('clears URL filters and restores matching form and request defaults', async () => {
    const harness = await RouterTestingHarness.create('/bookings?resourceId=Room-A&page=2&pageSize=25&sort=-start');
    http.expectOne(req => req.url === api && req.params.get('pageSize') === '25').flush({
      items: [sample], page: 2, pageSize: 25, totalCount: 26
    });
    harness.detectChanges();

    const view = harness.routeNativeElement!;
    view.querySelector<HTMLButtonElement>('form button[type="button"]')!.click();
    await harness.fixture.whenStable();
    const request = http.expectOne(req => req.url === api);
    expect(request.request.params.get('resourceId')).toBeNull();
    expect(request.request.params.get('page')).toBe('1');
    expect(request.request.params.get('pageSize')).toBe('10');
    expect(request.request.params.get('sort')).toBe('start');
    request.flush({ items: [sample], page: 1, pageSize: 10, totalCount: 1 });
    harness.detectChanges();

    expect(TestBed.inject(Router).url).toBe('/bookings');
    expect(view.querySelector<HTMLInputElement>('#filter-resource')?.value).toBe('');
    expect(view.querySelector<HTMLSelectElement>('#filter-sort')?.value).toBe('start');
    expect(view.querySelector<HTMLSelectElement>('#filter-size')?.selectedOptions[0]?.textContent?.trim()).toBe('10');
  });

  it('ignores a confirmation still in flight when the detail navigates to another booking', async () => {
    const harness = await RouterTestingHarness.create('/bookings/' + sample.id);
    http.expectOne(api + '/' + sample.id).flush(sample);
    harness.detectChanges();
    harness.routeNativeElement!.querySelector<HTMLButtonElement>('button.primary')!.click();
    const confirmation = http.expectOne({ url: api + '/' + sample.id + '/confirm', method: 'POST' });

    const other = { ...sample, id: '3ebd8417-2a50-4a26-a19f-8f4423a55b24', resourceId: 'Room-B' };
    await harness.navigateByUrl('/bookings/' + other.id);
    expect(confirmation.cancelled).toBeTrue();
    http.expectOne(api + '/' + other.id).flush(other);
    harness.detectChanges();
    expect(harness.routeNativeElement!.querySelector('#booking-title')?.textContent).toBe('Room-B');
  });

  it('validates a past start and a reversed range locally before calling the API', async () => {
    const harness = await RouterTestingHarness.create('/bookings/new');
    const view = harness.routeNativeElement!;
    writeInput(view, '#resource', 'Room-A');
    writeInput(view, '#customer-name', 'Ejemplo');
    writeInput(view, '#customer-email', 'demo@example.org');
    writeInput(view, '#start', localDateInput(new Date(Date.now() - 86400000).toISOString()));
    writeInput(view, '#end', localDateInput(new Date(Date.now() - 172800000).toISOString()));
    view.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    harness.detectChanges();

    http.expectNone(api);
    expect(view.querySelector('#start-error')?.textContent).toContain('en el futuro');
    expect(view.querySelector('#end-error')?.textContent).toContain('posterior al inicio');
  });

  it('updates the current list query without replacing focused rows or draft filters', async () => {
    const harness = await RouterTestingHarness.create('/bookings?resourceId=Room-A&page=2&sort=-start');
    const query = () => http.expectOne(req => req.url === api && req.params.get('page') === '2' &&
      req.params.get('sort') === '-start' && req.params.get('resourceId') === 'Room-A');
    query().flush({ items: [sample], page: 2, pageSize: 10, totalCount: 11 });
    harness.detectChanges();

    const view = harness.routeNativeElement!;
    const row = view.querySelector<HTMLElement>('tbody tr')!;
    writeInput(view, '#filter-resource', 'Borrador');
    row.focus();
    changes.next(sample.id);
    harness.detectChanges();
    expect(document.activeElement).toBe(row);
    expect(row.querySelector('[data-status]')?.textContent).toContain('Pendiente');

    query().flush({
      items: [{ ...sample, status: 'Confirmed' }], page: 2, pageSize: 10, totalCount: 11
    });
    harness.detectChanges();
    expect(view.querySelector('tbody tr')).toBe(row);
    expect(document.activeElement).toBe(row);
    expect(row.querySelector('[data-status]')?.textContent).toContain('Confirmada');
    expect(view.querySelector<HTMLInputElement>('#filter-resource')?.value).toBe('Borrador');
    expect(TestBed.inject(Router).url).toBe('/bookings?resourceId=Room-A&page=2&sort=-start');
  });

  it('refreshes a compact UUID detail only for the booking on the current route', async () => {
    const routeId = sample.id.replaceAll('-', '').toUpperCase();
    const otherId = 'd74ca520-0a05-451a-9d65-bbc7bee6d2e4';
    const url = api + '/' + routeId;
    const harness = await RouterTestingHarness.create('/bookings/' + routeId);
    http.expectOne({ url, method: 'GET' }).flush(sample);
    harness.detectChanges();

    changes.next(otherId);
    http.expectNone(request => request.url.startsWith(api + '/'));
    changes.next(sample.id);
    http.expectOne({ url, method: 'GET' }).flush({ ...sample, status: 'Confirmed' });
    harness.detectChanges();
    expect(harness.routeNativeElement!.querySelector('[data-status]')?.textContent).toContain('Confirmada');

    await harness.navigateByUrl('/bookings/' + otherId);
    const otherRead = http.expectOne({ url: api + '/' + otherId, method: 'GET' });
    changes.next(sample.id);
    http.expectNone(request => request.url.startsWith(api + '/'));
    expect(otherRead.cancelled).toBeFalse();
    otherRead.flush({ ...sample, id: otherId, resourceId: 'Room-B' });
  });

  it('keeps list rows after a bounded refresh failure and lets the user recover without duplicate reads', async () => {
    const harness = await RouterTestingHarness.create('/bookings?resourceId=Room-A');
    const query = () => http.expectOne(req => req.url === api && req.params.get('resourceId') === 'Room-A');
    const page = { items: [sample], page: 1, pageSize: 10, totalCount: 1 };
    query().flush(page);
    harness.detectChanges();
    const view = harness.routeNativeElement!;
    const row = view.querySelector('tbody tr');

    fakeAsync(() => {
      changes.next(sample.id);
      query().flush(null, { status: 503, statusText: 'Unavailable' });
      expect(view.querySelector('#results-refresh-status')?.textContent?.trim()).toBe('');
      tick(750);
      query().flush(null, { status: 503, statusText: 'Unavailable' });
      tick(3_000);
      http.expectNone(req => req.url === api);
      harness.detectChanges();
    })();

    expect(view.querySelector('#results-refresh-status')?.textContent).toContain('últimos datos disponibles');
    expect(view.querySelector('tbody tr')).toBe(row);
    const retry = view.querySelector<HTMLButtonElement>('.refresh-retry')!;
    retry.focus();
    retry.click();
    retry.click();
    const refresh = query();
    harness.detectChanges();
    expect(retry.getAttribute('aria-disabled')).toBe('true');
    expect(document.activeElement).toBe(retry);
    http.expectNone(req => req.url === api);
    refresh.flush({ ...page, items: [{ ...sample, status: 'Confirmed' }] });
    harness.detectChanges();
    expect(view.querySelector('.refresh-retry')).toBeNull();
    expect(view.querySelector('#results-refresh-status')?.textContent?.trim()).toBe('');
    expect(row?.querySelector('[data-status]')?.textContent).toContain('Confirmada');
  });

  it('reconciles after an in-flight action without resetting its error or the reason draft', async () => {
    const harness = await RouterTestingHarness.create('/bookings/' + sample.id);
    const url = api + '/' + sample.id;
    http.expectOne(url).flush(sample);
    harness.detectChanges();

    const view = harness.routeNativeElement!;
    writeInput(view, '#cancellation-reason', 'Borrador');
    changes.next('d74ca520-0a05-451a-9d65-bbc7bee6d2e4');
    http.expectNone(url);

    changes.next(null);
    const readBeforeAction = http.expectOne({ url, method: 'GET' });
    view.querySelector<HTMLButtonElement>('button.primary')!.click();
    expect(readBeforeAction.cancelled).toBeTrue();
    changes.next(sample.id);
    http.expectNone(url);

    http.expectOne({ url: url + '/confirm', method: 'POST' }).flush({
      code: 'booking.overlap'
    }, { status: 409, statusText: 'Conflict' });
    http.expectOne({ url, method: 'GET' }).flush(null, { status: 404, statusText: 'Not Found' });
    harness.detectChanges();
    expect(view.querySelector('#detail-refresh-status')?.textContent).toContain('últimos datos disponibles');
    expect(view.querySelector('[role="alert"]')?.textContent).toContain('coincide con este horario');
    expect(view.querySelector('[data-status]')?.textContent).toContain('Pendiente');

    view.querySelector<HTMLButtonElement>('.refresh-retry')!.click();
    const manualRead = http.expectOne({ url, method: 'GET' });
    changes.next(sample.id);
    expect(manualRead.cancelled).toBeTrue();
    http.expectOne({ url, method: 'GET' }).flush(sample);
    http.expectNone({ url: url + '/confirm', method: 'POST' });
    harness.detectChanges();
    expect(view.querySelector('#detail-refresh-status')?.textContent?.trim()).toBe('');
    expect(view.querySelector('[role="alert"]')?.textContent).toContain('coincide con este horario');
    expect(view.querySelector<HTMLInputElement>('#cancellation-reason')?.value).toBe('Borrador');
    expect(view.querySelector('[data-status]')?.textContent).toContain('Pendiente');
  });

  it('posts local wall times as UTC ISO and associates server validation with each field', async () => {
    const harness = await RouterTestingHarness.create('/bookings/new');
    const view = harness.routeNativeElement!;
    const start = localDateInput(new Date(Date.now() + 86400000 * 7).toISOString());
    const end = localDateInput(new Date(Date.now() + 86400000 * 8).toISOString());
    writeInput(view, '#resource', sample.resourceId);
    writeInput(view, '#customer-name', sample.customer.name);
    writeInput(view, '#customer-email', sample.customer.email);
    writeInput(view, '#start', start);
    writeInput(view, '#end', end);
    view.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();

    const request = http.expectOne({ url: api, method: 'POST' });
    expect(request.request.body).toEqual({
      resourceId: sample.resourceId,
      customer: sample.customer,
      start: new Date(start).toISOString(),
      end: new Date(end).toISOString()
    });
    request.flush({
      code: 'validation.failed',
      errors: { start: ['Debe ser futura.'], 'customer.email': ['Email no válido.'] }
    }, { status: 400, statusText: 'Bad Request' });
    harness.detectChanges();
    expect(view.querySelector('#start')?.getAttribute('aria-describedby')).toContain('start-error');
    expect(view.querySelector('#start-error')?.textContent).toContain('Debe ser futura.');
    expect(view.querySelector('#customer-email-error')?.textContent).toContain('Email no válido.');
  });
});

function writeInput(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector<HTMLInputElement>(selector)!;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
