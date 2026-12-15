import { Customer } from './customer';

export interface CreateBooking {
  resourceId: string;
  customer: Customer;
  start: string;
  end: string;
}
