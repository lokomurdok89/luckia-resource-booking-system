import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideZoneChangeDetection } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideRouter, Routes } from '@angular/router';
import { App } from './app/app';
import { problemInterceptor } from './app/core/http/problem.interceptor';

const routes: Routes = [
  { path: 'bookings', title: 'Reservas', loadComponent: () => import('./app/features/bookings/list/booking-list').then(m => m.BookingList) },
  { path: 'bookings/new', title: 'Nueva reserva', loadComponent: () => import('./app/features/bookings/form/booking-form').then(m => m.BookingForm) },
  { path: 'bookings/:id', title: 'Detalle de reserva', loadComponent: () => import('./app/features/bookings/detail/booking-detail').then(m => m.BookingDetail) },
  { path: '', pathMatch: 'full', redirectTo: 'bookings' },
  { path: '**', redirectTo: 'bookings' }
];

bootstrapApplication(App, {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes),
    provideHttpClient(withInterceptors([problemInterceptor]))
  ]
}).catch(error => console.error(error));
