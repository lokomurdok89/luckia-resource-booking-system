import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideZoneChangeDetection } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideRouter, Routes } from '@angular/router';
import { App } from './app/app';
import { problemInterceptor } from './app/data/problem';

const routes: Routes = [
  { path: 'bookings', title: 'Reservas', loadComponent: () => import('./app/bookings/booking-list').then(m => m.BookingList) },
  { path: 'bookings/new', title: 'Nueva reserva', loadComponent: () => import('./app/bookings/booking-form').then(m => m.BookingForm) },
  { path: 'bookings/:id', title: 'Detalle de reserva', loadComponent: () => import('./app/bookings/booking-detail').then(m => m.BookingDetail) },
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
