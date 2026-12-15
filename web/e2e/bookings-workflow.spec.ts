import { expect, Page, test } from '@playwright/test';
import type { CreateBooking } from '../src/app/features/bookings/models/create-booking';
import { bookingsUrl, createBooking, futureTime, inputFor, utcAt } from './bookings-fixture';

test('validates locally and shows errors from the real API before creating a pending booking', async ({ page, request }) => {
  const input = inputFor();
  const past = new Date(Date.now() - 86_400_000);
  const invalid = { ...input, start: past.toISOString(), end: utcAt(past, -60) };
  const badRange = await request.post(bookingsUrl, { data: invalid });
  expect(badRange.status()).toBe(400);
  expect(await badRange.json()).toMatchObject({
    code: 'validation.failed',
    errors: { start: expect.any(Array), end: expect.any(Array) }
  });

  await page.goto('/bookings/new');
  await fillForm(page, invalid);
  const submit = page.getByRole('button', { name: 'Crear reserva' });
  await submit.click();
  await expect(page.locator('#start-error')).toContainText('futuro');
  await expect(page.locator('#end-error')).toContainText('posterior');

  // Only the server sees the start as past. Make the outgoing end invalid after client validation
  // to exercise the server's end error too; route.continue sends the request to the real API.
  await page.clock.setFixedTime(new Date(Date.now() - 172_800_000));
  await fillForm(page, { ...invalid, end: utcAt(past, 60) });
  await page.route('**/api/bookings', route => {
    if (route.request().method() !== 'POST') return route.fallback();
    const data: CreateBooking = route.request().postDataJSON();
    return route.continue({ postData: { ...data, end: invalid.end } });
  }, { times: 1 });
  const rejected = page.waitForResponse(response => response.url().endsWith(bookingsUrl) &&
    response.request().method() === 'POST');
  await submit.click();
  const rejectedResponse = await rejected;
  expect(rejectedResponse.status()).toBe(400);
  const { errors } = await rejectedResponse.json();
  expect(errors).toMatchObject({ start: expect.any(Array), end: expect.any(Array) });
  await expect(page.locator('#start-error')).toContainText(errors.start[0]);
  await expect(page.locator('#end-error')).toContainText(errors.end[0]);
  await expect(page.getByLabel('Inicio', { exact: true })).toHaveAttribute('aria-describedby', /start-error/);
  await expect(page.getByLabel('Fin', { exact: true })).toHaveAttribute('aria-describedby', /end-error/);

  await fillForm(page, input);
  const created = page.waitForResponse(response => response.url().endsWith(bookingsUrl) &&
    response.request().method() === 'POST');
  await submit.click();
  const response = await created;
  expect(response.status()).toBe(201);
  expect(response.request().postDataJSON()).toMatchObject({ start: input.start, end: input.end });
  const booking = await response.json();
  expect(new URL(response.headers()['location'], response.url()).pathname).toBe(bookingsUrl + '/' + booking.id);
  await expect(page).toHaveURL(new RegExp('/bookings/' + booking.id + '$'));
  await expect(page.getByRole('heading', { name: input.resourceId })).toBeVisible();
  await expect(page.locator('[data-status]')).toHaveText('Pendiente');

  await page.goto('/bookings?resourceId=' + input.resourceId);
  const row = page.getByRole('row').filter({ hasText: input.resourceId });
  await expect(row).toContainText('Pendiente');
  await row.focus();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(new RegExp('/bookings/' + booking.id + '$'));
});

test('blocks overlap, allows adjacency and rejects repeated cancellation', async ({ page, request }) => {
  const first = inputFor();
  const start = new Date(first.start);
  const confirmed = await createBooking(request, first);
  const overlap = await createBooking(request, inputFor(first.resourceId, start, 30, 90));
  const adjacent = await createBooking(request, inputFor(first.resourceId, start, 60, 120));

  await page.goto('/bookings/' + confirmed.id);
  await page.getByRole('button', { name: 'Confirmar reserva' }).click();
  await expect(page.locator('[data-status]')).toHaveText('Confirmada');

  await page.goto('/bookings/' + overlap.id);
  const conflict = page.waitForResponse(response => response.url().endsWith('/' + overlap.id + '/confirm'));
  await page.getByRole('button', { name: 'Confirmar reserva' }).click();
  const conflictResponse = await conflict;
  expect(conflictResponse.status()).toBe(409);
  expect(await conflictResponse.json()).toMatchObject({ code: 'booking.overlap' });
  await expect(page.getByRole('alert')).toContainText('coincide con este horario');
  await expect(page.locator('[data-status]')).toHaveText('Pendiente');

  await page.goto('/bookings/' + adjacent.id);
  await page.getByRole('button', { name: 'Confirmar reserva' }).click();
  await expect(page.locator('[data-status]')).toHaveText('Confirmada');
  const reason = 'Reprogramación de la prueba';
  await page.getByLabel('Motivo de cancelación (opcional)').fill(reason);
  const cancellation = page.waitForResponse(response => response.url().endsWith('/' + adjacent.id + '/cancel'));
  await page.getByRole('button', { name: 'Cancelar reserva' }).click();
  const cancellationResponse = await cancellation;
  expect(cancellationResponse.status()).toBe(200);
  expect(cancellationResponse.request().postDataJSON()).toEqual({ reason });
  await expect(page.locator('[data-status]')).toHaveText('Cancelada');
  await expect(page.getByRole('button', { name: 'Cancelar reserva' })).toHaveCount(0);

  const repeated = await request.post(bookingsUrl + '/' + adjacent.id + '/cancel', { data: { reason } });
  expect(repeated.status()).toBe(422);
  expect(await repeated.json()).toMatchObject({ code: 'booking.invalid_transition' });
});

test('intersects ranges, sorts and paginates without losing URL filters on reload', async ({ page, request }) => {
  const seed = inputFor();
  const t = futureTime();
  const slots = [
    { begin: -60, end: 0, name: 'Límite excluido' },
    { begin: -30, end: 30, name: 'Primero' },
    { begin: 30, end: 90, name: 'Segundo' },
    { begin: 90, end: 150, name: 'Tercero' },
    { begin: 120, end: 180, name: 'Final excluido' }
  ];
  await Promise.all([
    ...slots.map(({ begin, end, name }) => createBooking(request, {
      ...inputFor(seed.resourceId, t, begin, end),
      customer: { ...seed.customer, name }
    })),
    createBooking(request, inputFor())
  ]);

  const filters = new URLSearchParams({
    resourceId: seed.resourceId, from: utcAt(t), to: utcAt(t, 120), sort: '-start', pageSize: '1'
  });
  await page.goto('/bookings?' + filters);
  const rows = page.locator('tbody tr');
  await expect(rows).toHaveCount(1);
  await expect(rows.first()).toContainText('Tercero');
  await expect(page.getByRole('navigation', { name: 'Paginación de reservas' }).getByRole('status'))
    .toContainText('Página 1 · 3 reservas');

  const next = page.getByRole('button', { name: 'Siguiente' });
  await next.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Resultados' })).toBeFocused();
  await expect(rows.first()).toContainText('Segundo');
  const current = new URL(page.url());
  expect(current.searchParams.get('page')).toBe('2');
  for (const [key, value] of filters) expect(current.searchParams.get(key)).toBe(value);

  await page.reload();
  await expect(rows.first()).toContainText('Segundo');
  await expect(page.getByLabel('Recurso', { exact: true })).toHaveValue(seed.resourceId);
  await expect(page.getByLabel('Desde')).toHaveValue(utcAt(t).slice(0, 16));
  await expect(page.getByLabel('Hasta')).toHaveValue(utcAt(t, 120).slice(0, 16));
  await expect(page.getByLabel('Orden')).toHaveValue('-start');
  await next.click();
  await expect(rows.first()).toContainText('Primero');
  await expect(next).toBeDisabled();
});

async function fillForm(page: Page, input: CreateBooking): Promise<void> {
  await page.getByLabel('Recurso', { exact: true }).fill(input.resourceId);
  await page.getByLabel('Nombre', { exact: true }).fill(input.customer.name);
  await page.getByLabel('Correo electrónico', { exact: true }).fill(input.customer.email);
  await page.getByLabel('Inicio', { exact: true }).fill(input.start.slice(0, 16));
  await page.getByLabel('Fin', { exact: true }).fill(input.end.slice(0, 16));
}
