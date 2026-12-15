import { randomUUID } from 'node:crypto';
import { APIRequestContext, expect } from '@playwright/test';
import type { Booking } from '../src/app/features/bookings/models/booking';
import type { CreateBooking } from '../src/app/features/bookings/models/create-booking';

export const bookingsUrl = '/api/bookings';

export function futureTime(): Date {
  const date = new Date();
  date.setUTCDate(date.getUTCDate() + 3);
  date.setUTCHours(10, 0, 0, 0);
  return date;
}

export function utcAt(date: Date, minutes = 0): string {
  return new Date(date.getTime() + minutes * 60_000).toISOString();
}

export function inputFor(resourceId = 'E2E-' + randomUUID(), start = futureTime(), begin = 0, finish = 60): CreateBooking {
  return {
    resourceId,
    start: utcAt(start, begin),
    end: utcAt(start, finish),
    customer: { name: 'Cliente de prueba', email: 'cliente@example.org' }
  };
}

export async function createBooking(request: APIRequestContext, input: CreateBooking): Promise<Booking> {
  const response = await request.post(bookingsUrl, { data: input });
  expect(response.status()).toBe(201);
  const booking: Booking = await response.json();
  expect(new URL(response.headers()['location'], response.url()).pathname).toBe(bookingsUrl + '/' + booking.id);
  expect(booking.status).toBe('Pending');
  return booking;
}
