import { DestroyRef, inject, Injectable, NgZone } from '@angular/core';
import { HubConnectionBuilder } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { API_BASE } from '../../core/config/api-base';

const changedEvent = 'BookingChanged';
const bookingIdPattern = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
const restartDelayMs = 5_000;

@Injectable({ providedIn: 'root' })
export class BookingUpdates {
  private readonly destroyRef = inject(DestroyRef);
  private readonly zone = inject(NgZone);
  private readonly updates = new Subject<string | null>();
  private readonly connection = new HubConnectionBuilder()
    .withUrl(inject(API_BASE).replace(/\/$/, '') + '/hubs/bookings', { withCredentials: false })
    .withAutomaticReconnect()
    .build();

  private restart?: ReturnType<typeof setTimeout>;

  // Null asks views to reconcile changes potentially missed while connecting.
  readonly changes$ = this.updates.asObservable();

  constructor() {
    this.connection.on(changedEvent, this.onChanged);
    this.connection.onreconnected(() => this.updates.next(null));
    this.connection.onclose(() => this.scheduleRestart());
    this.destroyRef.onDestroy(() => {
      clearTimeout(this.restart);
      this.connection.off(changedEvent, this.onChanged);
      this.updates.complete();
      void this.connection.stop().catch(() => undefined);
    });
    // Hub heartbeats and reconnect timers must not hold Angular's zone open.
    this.zone.runOutsideAngular(() => this.connect());
  }

  private readonly onChanged = (id: unknown): void => {
    if (typeof id === 'string' && bookingIdPattern.test(id)) this.updates.next(id.toLowerCase());
  };

  private connect(): void {
    void this.connection.start().then(
      () => this.updates.next(null),
      () => this.scheduleRestart()
    );
  }

  private scheduleRestart(): void {
    if (this.destroyRef.destroyed || this.restart !== undefined) return;
    this.restart = setTimeout(() => {
      this.restart = undefined;
      this.connect();
    }, restartDelayMs);
  }
}
