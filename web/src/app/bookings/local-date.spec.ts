import { localDateInput, localDateToIso } from './local-date';

describe('local date conversion', () => {
  it('round-trips the same instant through the local minutes input', () => {
    const iso = '2035-01-02T10:00:00.000Z';
    expect(localDateToIso(localDateInput(iso))).toBe(iso);
  });

  it('rejects malformed or normalized invalid input instead of adjusting it', () => {
    expect(localDateToIso('2035-02-30T10:00')).toBeNull();
    expect(localDateToIso('2035-01-02T10:00Z')).toBeNull();
    expect(localDateToIso('')).toBeNull();
  });
});
