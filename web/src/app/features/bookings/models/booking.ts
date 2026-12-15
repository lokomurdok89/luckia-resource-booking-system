import { BookingStatus } from './booking-status';
import { CreateBooking } from './create-booking';

export interface Booking extends CreateBooking {
  id: string;
  status: BookingStatus;
  createdAt: string;
  confirmedAt: string | null;
  cancelledAt: string | null;
}
