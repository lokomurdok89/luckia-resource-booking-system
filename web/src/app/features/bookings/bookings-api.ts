import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API_BASE } from '../../core/config/api-base';
import { Booking } from './models/booking';
import { BookingFilters } from './models/booking-filters';
import { BookingPage } from './models/booking-page';
import { CreateBooking } from './models/create-booking';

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
