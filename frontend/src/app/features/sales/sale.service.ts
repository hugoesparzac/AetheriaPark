import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Buyer, BuyerInput } from '../buyers/buyer.service';

export interface SaleContext {
  parkDate: string;
  windowEndDate: string;
}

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
  isPast: boolean;
}

export interface SaleTicketInput {
  rideId: string;
  usageDate: string;
  usageTime: string;
}

export interface SaleInput {
  buyerId: string;
  tickets: SaleTicketInput[];
}

export interface SaleTicketSummary {
  id: string;
  ticketCode: string;
  rideId: string;
  rideName: string;
  usageDate: string;
  usageTime: string;
  unitPrice: number;
}

export interface SaleSummary {
  id: string;
  buyer: Buyer;
  saleDate: string;
  totalAmount: number;
  tickets: SaleTicketSummary[];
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

  context(): Observable<SaleContext> {
    return this.http.get<SaleContext>('/api/sales/context');
  }

  rides(): Observable<SaleRide[]> {
    return this.http.get<SaleRide[]>('/api/sales/rides');
  }

  slots(rideId: string, date: string): Observable<SaleSlot[]> {
    const params = new HttpParams().set('date', date);
    return this.http.get<SaleSlot[]>(`/api/sales/rides/${rideId}/slots`, { params });
  }

  create(input: SaleInput): Observable<SaleSummary> {
    return this.http.post<SaleSummary>('/api/sales', input);
  }
}
