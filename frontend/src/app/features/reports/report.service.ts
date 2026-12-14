import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export type ReportRideStatus = 'Active' | 'Inactive' | 'Removed';

export interface ReportRideOption {
  id: string;
  name: string;
  status: ReportRideStatus;
}

export interface ReportContext {
  parkDate: string;
  parkTimeZone: string;
  rides: ReportRideOption[];
}

export interface DailyTicketsReport {
  date: string;
  rideId: string | null;
  rideName: string | null;
  count: number;
}

@Injectable({ providedIn: 'root' })
export class ReportService {
  private readonly http = inject(HttpClient);

  context(): Observable<ReportContext> {
    return this.http.get<ReportContext>('/api/reports/context');
  }

  dailyTickets(date: string, rideId?: string): Observable<DailyTicketsReport> {
    let params = new HttpParams().set('date', date);
    if (rideId) {
      params = params.set('rideId', rideId);
    }
    return this.http.get<DailyTicketsReport>('/api/reports/daily-tickets', { params });
  }
}
