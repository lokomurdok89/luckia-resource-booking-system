import { NgZone } from '@angular/core';
import { fakeAsync, flushMicrotasks, TestBed, tick } from '@angular/core/testing';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { BookingUpdates } from './booking-updates';

describe('BookingUpdates', () => {
  it('normalizes valid changes, retries initial failures and reconciles after reconnect', fakeAsync(() => {
    const hub = jasmine.createSpyObj<HubConnection>('hub', ['on', 'off', 'start', 'stop', 'onreconnected', 'onclose']);
    hub.start.and.callFake(() => hub.start.calls.count() === 1 ? Promise.reject(new Error('offline')) : Promise.resolve());
    hub.stop.and.resolveTo();
    spyOn(HubConnectionBuilder.prototype, 'build').and.returnValue(hub);
    spyOn(TestBed.inject(NgZone), 'runOutsideAngular').and.callFake(work => work());

    const results: Array<string | null> = [];
    TestBed.inject(BookingUpdates).changes$.subscribe(event => results.push(event));
    flushMicrotasks();
    expect(results).toEqual([]);
    tick(5_000);
    expect(hub.start).toHaveBeenCalledTimes(2);
    expect(results).toEqual([null]);

    const receive = hub.on.calls.mostRecent().args[1];
    const reconnect = hub.onreconnected.calls.mostRecent().args[0];
    receive({ id: 'not a string' });
    receive('not a booking id');
    receive('275FA438-8EEB-4233-B91C-845D630059DC');
    reconnect();
    expect(results).toEqual([null, '275fa438-8eeb-4233-b91c-845d630059dc', null]);

    hub.onclose.calls.mostRecent().args[0]();
    TestBed.resetTestingModule();
    flushMicrotasks();
    tick(5_000);
    expect(hub.off).toHaveBeenCalledWith('BookingChanged', receive);
    expect(hub.stop).toHaveBeenCalledTimes(1);
    expect(hub.start).toHaveBeenCalledTimes(2);
  }));
});
