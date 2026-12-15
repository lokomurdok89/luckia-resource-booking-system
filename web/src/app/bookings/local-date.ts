export function localDateInput(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  const digits = (value: number) => String(value).padStart(2, '0');
  return String(date.getFullYear()).padStart(4, '0') + '-' + digits(date.getMonth() + 1) + '-' +
    digits(date.getDate()) + 'T' + digits(date.getHours()) + ':' + digits(date.getMinutes());
}

export function localDateToIso(value: string): string | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)) return null;
  // Reject local wall times that the browser silently rolls forward (e.g. a DST gap).
  if (localDateInput(value) !== value) return null;
  return new Date(value).toISOString();
}
