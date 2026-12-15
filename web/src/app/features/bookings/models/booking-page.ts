import { Booking } from './booking';

export interface BookingPage {
  items: Booking[];
  page: number;
  pageSize: number;
  totalCount: number;
}
