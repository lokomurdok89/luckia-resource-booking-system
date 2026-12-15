import { expect, Page, test, WebSocket } from '@playwright/test';
import { bookingsUrl, createBooking, inputFor } from './bookings-fixture';

test('refreshes list and detail through actual SignalR without resetting focus or drafts', async ({ page, context, request }) => {
  const input = inputFor();
  const booking = await createBooking(request, input);
  const detail = await context.newPage();
  const listUrl = '/bookings?resourceId=' + input.resourceId + '&sort=-start';
  const detailUrl = '/bookings/' + booking.id.replaceAll('-', '').toUpperCase();

  const [listSocket, detailSocket] = await Promise.all([
    openLivePage(page, listUrl),
    openLivePage(detail, detailUrl)
  ]);
  const row = page.getByRole('row').filter({ hasText: input.resourceId }).filter({
    has: page.getByRole('cell', { name: input.customer.name, exact: true })
  });
  const reason = detail.getByLabel('Motivo de cancelación (opcional)');
  const status = detail.locator('[data-status]');
  await expect(row).toContainText('Pendiente');
  await expect(status).toHaveText('Pendiente');

  await page.getByLabel('Recurso', { exact: true }).fill('Filtro sin aplicar');
  await reason.fill('Motivo sin enviar');
  await row.focus();
  await reason.focus();

  const listEvent = waitForChange(listSocket, booking.id);
  const detailEvent = waitForChange(detailSocket, booking.id);
  const confirmed = await request.post(bookingsUrl + '/' + booking.id + '/confirm');
  expect(confirmed.status()).toBe(200);
  await Promise.all([listEvent, detailEvent]);

  await expect(row).toContainText('Confirmada');
  await expect(status).toHaveText('Confirmada');
  await expect(page.getByLabel('Recurso', { exact: true })).toHaveValue('Filtro sin aplicar');
  await expect(reason).toHaveValue('Motivo sin enviar');
  await expect(row).toBeFocused();
  await expect(reason).toBeFocused();
  await expect(page).toHaveURL(new RegExp(listUrl.replace('?', '\\?') + '$'));
  await expect(detail).toHaveURL(new RegExp(detailUrl + '$'));

  const cancelledEvent = waitForChange(detailSocket, booking.id);
  const cancelled = await request.post(bookingsUrl + '/' + booking.id + '/cancel', {
    data: { reason: 'Actualización externa' }
  });
  expect(cancelled.status()).toBe(200);
  await cancelledEvent;
  await expect(row).toContainText('Cancelada');
  await expect(status).toHaveText('Cancelada');
  await expect(detail.getByRole('heading', { name: 'Detalle de reserva' })).toBeFocused();

  const newcomer = 'Nueva reserva externa';
  await createBooking(request, { ...input, customer: { ...input.customer, name: newcomer } });
  await expect(page.getByRole('row').filter({ hasText: newcomer })).toContainText('Pendiente');
  await expect(row).toBeFocused();
});

async function openLivePage(page: Page, url: string): Promise<WebSocket> {
  const connected = page.waitForEvent('websocket', socket => new URL(socket.url()).pathname === '/api/hubs/bookings')
    .then(async socket => {
      await socket.waitForEvent('framereceived', {
        predicate: frame => frame.payload.toString().split('\x1e').includes('{}'),
        timeout: 10_000
      });
      return socket;
    });
  await page.goto(url);
  return connected;
}

function waitForChange(socket: WebSocket, id: string) {
  return socket.waitForEvent('framereceived', {
    predicate: frame => {
      const payload = frame.payload.toString();
      return payload.includes('"target":"BookingChanged"') && payload.includes('"' + id + '"');
    },
    timeout: 10_000
  });
}
