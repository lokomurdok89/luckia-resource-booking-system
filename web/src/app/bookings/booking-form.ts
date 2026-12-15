import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { BookingsApi } from '../data/bookings-api';
import { ApiProblem } from '../data/problem';
import { localDateToIso } from './local-date';

const fieldKeys = {
  resourceId: 'resourceId',
  name: 'customer.name',
  email: 'customer.email',
  start: 'start',
  end: 'end'
} as const;
type Field = keyof typeof fieldKeys;

const requiredText: ValidatorFn = control => String(control.value).trim() ? null : { required: true };
const nameLength: ValidatorFn = control => String(control.value).trim().length <= 100 ? null : { maxlength: true };
const localTime: ValidatorFn = control =>
  !control.value || localDateToIso(control.value) ? null : { localTime: true };
const future: ValidatorFn = control => {
  const iso = localDateToIso(control.value);
  return !iso || new Date(iso).getTime() > Date.now() ? null : { future: true };
};

const validRange: ValidatorFn = control => {
  const start = localDateToIso(control.get('start')?.value ?? '');
  const end = localDateToIso(control.get('end')?.value ?? '');
  return start && end && start >= end ? { range: true } : null;
};

@Component({
  selector: 'app-booking-form',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './booking-form.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BookingForm {
  private readonly api = inject(BookingsApi);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly saving = signal(false);
  protected readonly problem = signal<ApiProblem | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    resourceId: ['', requiredText],
    name: ['', [requiredText, nameLength]],
    email: ['', [requiredText, Validators.email]],
    start: ['', [Validators.required, localTime, future]],
    end: ['', [Validators.required, localTime]]
  }, { validators: validRange });

  protected errors(field: Field): string[] {
    const remote = this.problem()?.fields[fieldKeys[field]];
    if (remote?.length) return remote;
    const control = this.form.controls[field];
    if (!control.touched) return [];
    if (control.hasError('required')) return ['Este campo es obligatorio.'];
    if (control.hasError('maxlength')) return ['Introduce como máximo 100 caracteres.'];
    if (control.hasError('email')) return ['Introduce un correo electrónico válido.'];
    if (control.hasError('localTime')) return ['Introduce una fecha y hora local válida.'];
    if (control.hasError('future')) return ['El inicio debe estar en el futuro.'];
    if (field === 'end' && this.form.hasError('range')) return ['El fin debe ser posterior al inicio.'];
    return [];
  }

  protected clearField(field: Field): void {
    const problem = this.problem();
    if (problem?.fields[fieldKeys[field]]) {
      const fields = { ...problem.fields };
      delete fields[fieldKeys[field]];
      this.problem.set(new ApiProblem(problem.message, fields));
    }
  }

  protected submit(): void {
    if (this.saving()) return;
    this.problem.set(null);
    this.form.markAllAsTouched();
    this.form.controls.start.updateValueAndValidity();
    if (this.form.invalid) return;

    const value = this.form.getRawValue();
    const start = localDateToIso(value.start);
    const end = localDateToIso(value.end);
    if (!start || !end) return;

    this.saving.set(true);
    this.api.create({
      resourceId: value.resourceId.trim(),
      customer: { name: value.name.trim(), email: value.email.trim() },
      start,
      end
    }).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.saving.set(false))
    ).subscribe({
      next: booking => void this.router.navigate(['/bookings', booking.id]),
      error: (problem: ApiProblem) => this.problem.set(problem)
    });
  }
}
