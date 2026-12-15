import { afterNextRender, Injector } from '@angular/core';

export function preserveResultFocus(host: HTMLElement, heading: HTMLElement | undefined, injector: Injector): void {
  const document = host.ownerDocument;
  const focused = document.activeElement;
  if (!heading || !focused || !host.contains(focused)) return;

  afterNextRender({ write: () => {
    // Preserve the active control unless the update actually removed it.
    if (!focused.isConnected && document.activeElement === document.body && heading.isConnected) {
      heading.focus();
    }
  } }, { injector });
}
