import { BookingSort } from './booking-sort';

export interface BookingFilters {
  resourceId: string;
  from: string;
  to: string;
  page: number;
  pageSize: number;
  sort: BookingSort;
}
