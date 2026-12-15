import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable, InjectionToken } from '@angular/core';
import { Booking, BookingFilters, BookingPage, CreateBooking } from './bookings';

export const API_BASE = new InjectionToken<string>('API base', {
  providedIn: 'root',
  factory: () => inject(DOCUMENT).querySelector('meta[name="api-base"]')?.getAttribute('content') || '/api'
});

@Injectable({ providedIn: 'root' })
export class BookingsApi {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE).replace(/\/$/, '') + '/bookings';

  list(filters: BookingFilters) {
    const { resourceId, from, to, page, pageSize, sort } = filters;
    return this.http.get<BookingPage>(this.base, {
      params: {
        page, pageSize, sort,
        ...(resourceId && { resourceId }),
        ...(from && { from }),
        ...(to && { to })
      }
    });
  }

  get(id: string) {
    return this.http.get<Booking>(this.url(id));
  }

  create(booking: CreateBooking) {
    return this.http.post<Booking>(this.base, booking);
  }

  confirm(id: string) {
    return this.http.post<Booking>(this.url(id) + '/confirm', null);
  }

  cancel(id: string, reason: string) {
    return this.http.post<Booking>(this.url(id) + '/cancel', reason ? { reason } : {});
  }

  private url(id: string): string {
    return this.base + '/' + encodeURIComponent(id);
  }
}
