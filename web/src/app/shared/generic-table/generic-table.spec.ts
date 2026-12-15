import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { GenericTable } from './generic-table';
import { TableRow } from './table-row';

interface Item { id: string; title: string }

@Component({
  imports: [GenericTable, TableRow],
  template: `
    <app-generic-table [items]="items" [rowKey]="key" [columnCount]="1" caption="Recursos"
      emptyText="Sin coincidencias" [loading]="loading" (rowClick)="selected.push($event)">
      <ng-template #header><th scope="col">Nombre</th></ng-template>
      <ng-template [appTableRow]="items" let-item><td>{{ item.title }}</td></ng-template>
    </app-generic-table>
  `
})
class Host {
  items: Item[] = [{ id: 'a', title: 'Room-A' }, { id: 'b', title: 'Room-B' }];
  loading = false;
  readonly key = (item: Item) => item.id;
  readonly selected: Item[] = [];
}

describe('GenericTable', () => {
  function setup() {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    return { fixture, host: fixture.componentInstance, element: fixture.nativeElement as HTMLElement };
  }

  it('renders the projected header and rows', () => {
    const { element } = setup();
    expect(element.querySelector('th')?.textContent).toContain('Nombre');
    expect([...element.querySelectorAll('tbody td')].map(cell => cell.textContent?.trim()))
      .toEqual(['Room-A', 'Room-B']);
  });

  it('distinguishes the empty state from loading', () => {
    const { fixture, host, element } = setup();
    host.items = [];
    fixture.detectChanges();
    expect(element.querySelector('tbody')?.textContent).toContain('Sin coincidencias');
    host.loading = true;
    fixture.detectChanges();
    expect(element.querySelector('[role="status"]')?.textContent).toContain('Cargando');
    expect(element.querySelector('tbody')?.textContent).not.toContain('Sin coincidencias');
  });

  it('emits the exact item by click or by Enter on a focusable row', () => {
    const { host, element } = setup();
    const [first, second] = element.querySelectorAll<HTMLTableRowElement>('tbody tr');
    first.click();
    expect(second.tabIndex).toBe(0);
    second.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    expect(host.selected[0]).toBe(host.items[0]);
    expect(host.selected[1]).toBe(host.items[1]);
    expect(host.selected.length).toBe(2);
  });
});
