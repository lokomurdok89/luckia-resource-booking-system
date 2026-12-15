import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, contentChild, input, output, TemplateRef } from '@angular/core';
import { TableRow } from './table-row';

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
  protected readonly row = contentChild.required(TableRow<T>);
}
