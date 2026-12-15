export type BookingStatus = 'Pending' | 'Confirmed' | 'Cancelled';
export type BookingSort = 'start' | '-start';

export interface Customer {
  name: string;
  email: string;
}

export interface CreateBooking {
  resourceId: string;
  customer: Customer;
  start: string;
  end: string;
}

export interface Booking extends CreateBooking {
  id: string;
  status: BookingStatus;
  createdAt: string;
  confirmedAt: string | null;
  cancelledAt: string | null;
}

export interface BookingFilters {
  resourceId: string;
  from: string;
  to: string;
  page: number;
  pageSize: number;
  sort: BookingSort;
}

export interface BookingPage {
  items: Booking[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export const statusLabel: Record<BookingStatus, string> = {
  Pending: 'Pendiente',
  Confirmed: 'Confirmada',
  Cancelled: 'Cancelada'
};
