import { Directive, inject, input, TemplateRef } from '@angular/core';

interface RowContext<T> {
  $implicit: T;
}

@Directive({ selector: 'ng-template[appTableRow]' })
export class TableRow<T> {
  readonly appTableRow = input.required<readonly T[]>();
  readonly template = inject<TemplateRef<RowContext<T>>>(TemplateRef);

  static ngTemplateContextGuard<T>(_directive: TableRow<T>, context: unknown): context is RowContext<T> {
    return true;
  }
}
