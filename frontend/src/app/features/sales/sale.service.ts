import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Buyer, BuyerInput } from '../buyers/buyer.service';

export interface SaleRide {
  id: string;
  name: string;
  ticketPrice: number;
}

export interface SaleSlot {
  startTime: string;
  endTime: string;
  capacity: number;
  remaining: number;
}

@Injectable({ providedIn: 'root' })
export class SaleService {
  private readonly http = inject(HttpClient);

  searchBuyers(search: string): Observable<Buyer[]> {
    const params = new HttpParams().set('search', search.trim());
    return this.http.get<Buyer[]>('/api/sales/buyers', { params });
  }

  quickRegisterBuyer(input: BuyerInput): Observable<Buyer> {
    return this.http.post<Buyer>('/api/sales/buyers', input);
  }

  rides(): Observable<SaleRide[]> {
    return this.http.get<SaleRide[]>('/api/sales/rides');
  }

  slots(rideId: string, date: string): Observable<SaleSlot[]> {
    const params = new HttpParams().set('date', date);
    return this.http.get<SaleSlot[]>(`/api/sales/rides/${rideId}/slots`, { params });
  }
}
