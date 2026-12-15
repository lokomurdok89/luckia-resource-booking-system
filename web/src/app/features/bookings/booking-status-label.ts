import { BookingStatus } from './models/booking-status';

export const statusLabel: Record<BookingStatus, string> = {
  Pending: 'Pendiente',
  Confirmed: 'Confirmada',
  Cancelled: 'Cancelada'
};
