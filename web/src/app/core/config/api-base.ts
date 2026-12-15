import { DOCUMENT } from '@angular/common';
import { inject, InjectionToken } from '@angular/core';

export const API_BASE = new InjectionToken<string>('API base', {
  providedIn: 'root',
  factory: () => inject(DOCUMENT).querySelector('meta[name="api-base"]')?.getAttribute('content') || '/api'
});
