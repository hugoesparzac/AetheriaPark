import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../../shared/pagination/paged-result';
import { Buyer, BuyerInput } from '../buyers/buyer.service';

export interface SaleContext {
  parkDate: string;
  windowEndDate: string;
  parkTimeZone: string;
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
  rescheduleCount?: number;
  checkedInAt?: string | null;
  canReschedule?: boolean;
  canCancel?: boolean;
}

export interface SaleTicketRescheduleInput {
  usageDate: string;
  usageTime: string;
}

export interface SaleTicketCancellation {
  totalAmount: number;
  saleCanceled: boolean;
}

export interface SaleSummary {
  id: string;
  buyer: Buyer;
  saleDate: string;
  totalAmount: number;
  tickets: SaleTicketSummary[];
}

export interface SaleListItem {
  id: string;
  buyerFullName: string;
  buyerDocumentNumber: string;
  saleDate: string;
  totalAmount: number;
  ticketCount: number;
}

export interface SaleDetail {
  id: string;
  employeeName: string;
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

  listSales(
    search: string | undefined,
    page: number,
    pageSize: number
  ): Observable<PagedResult<SaleListItem>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    const normalizedSearch = search?.trim();
    if (normalizedSearch) {
      params = params.set('search', normalizedSearch);
    }
    return this.http.get<PagedResult<SaleListItem>>('/api/sales', { params });
  }

  getSale(id: string): Observable<SaleDetail> {
    return this.http.get<SaleDetail>(`/api/sales/${id}`);
  }

  rescheduleTicket(
    saleId: string,
    ticketId: string,
    input: SaleTicketRescheduleInput
  ): Observable<SaleTicketSummary> {
    return this.http.post<SaleTicketSummary>(
      `/api/sales/${saleId}/tickets/${ticketId}/reschedule`,
      input
    );
  }

  cancelTicket(saleId: string, ticketId: string): Observable<SaleTicketCancellation> {
    return this.http.delete<SaleTicketCancellation>(`/api/sales/${saleId}/tickets/${ticketId}`);
  }

  cancelSale(saleId: string): Observable<void> {
    return this.http.delete<void>(`/api/sales/${saleId}`);
  }
}
