import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface CheckInRide {
  id: string;
  name: string;
}

export interface CheckInTicket {
  ticketId: string;
  ticketCode: string;
  rideId: string;
  rideName: string;
  usageDate: string;
  usageTime: string;
  buyerFirstName: string;
  buyerLastName: string;
  buyerDocumentNumber: string;
  checkedInAt: string;
  parkTimeZone: string;
}

@Injectable({ providedIn: 'root' })
export class CheckInService {
  private readonly http = inject(HttpClient);

  rides(): Observable<CheckInRide[]> {
    return this.http.get<CheckInRide[]>('/api/tickets/check-in/rides');
  }

  checkIn(rideId: string, ticketCode: string): Observable<CheckInTicket> {
    return this.http.post<CheckInTicket>('/api/tickets/check-in', {
      rideId,
      ticketCode,
    });
  }
}
