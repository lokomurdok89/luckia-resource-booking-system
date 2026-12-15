import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, contentChild, Directive, input, output, TemplateRef } from '@angular/core';

interface RowContext<T> {
  $implicit: T;
}

@Directive({ selector: 'ng-template[appTableRow]' })
export class TableRow<T> {
  readonly appTableRow = input.required<readonly T[]>();

  static ngTemplateContextGuard<T>(_directive: TableRow<T>, context: unknown): context is RowContext<T> {
    return true;
  }
}

@Component({
  selector: 'app-generic-table',
  imports: [NgTemplateOutlet],
  templateUrl: './generic-table.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class GenericTable<T> {
  readonly items = input.required<readonly T[]>();
  readonly rowKey = input.required<(item: T) => string>();
  readonly columnCount = input.required<number>();
  readonly caption = input.required<string>();
  readonly loading = input(false);
  readonly emptyText = input('Sin datos');
  readonly rowClick = output<T>();

  protected readonly header = contentChild.required<TemplateRef<unknown>>('header');
  protected readonly row = contentChild.required(TableRow, { read: TemplateRef<RowContext<T>> });
}
