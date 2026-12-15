import { ValidatorFn } from '@angular/forms';
import { localDateToIso } from '../local-date';

export const requiredText: ValidatorFn = control => String(control.value).trim() ? null : { required: true };

export const nameLength: ValidatorFn = control => String(control.value).trim().length <= 100
  ? null
  : { maxlength: true };

export const localTime: ValidatorFn = control =>
  !control.value || localDateToIso(control.value) ? null : { localTime: true };

export const future: ValidatorFn = control => {
  const iso = localDateToIso(control.value);
  return !iso || new Date(iso).getTime() > Date.now() ? null : { future: true };
};

export const validRange: ValidatorFn = control => {
  const start = localDateToIso(control.get('start')?.value ?? '');
  const end = localDateToIso(control.get('end')?.value ?? '');
  return start && end && start >= end ? { range: true } : null;
};
