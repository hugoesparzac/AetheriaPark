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

export interface DailyRevenueReport {
  date: string;
  netAmount: number;
  saleCount: number;
}

export interface MonthlyRevenueReport {
  month: number;
  year: number;
  netAmount: number;
  saleCount: number;
}

export type OperatorAssignedRideStatus = 'Active' | 'Inactive';

export interface OperatorAssignedRide {
  rideId: string;
  name: string;
  status: OperatorAssignedRideStatus;
}

export interface OperatorAssignment {
  employeeId: string;
  fullName: string;
  documentNumber: string;
  email: string;
  assignedRideCount: number;
  rides: OperatorAssignedRide[];
}

export interface OperatorAssignmentsReport {
  totalOperators: number;
  unassignedOperators: number;
  operators: OperatorAssignment[];
}

export type TopBuyerStatus = 'Active' | 'Removed';

export interface TopBuyer {
  buyerId: string;
  fullName: string;
  documentNumber: string;
  ticketCount: number;
  netAmount: number;
  status: TopBuyerStatus;
}

export interface TopMonthlyBuyerReport {
  month: number;
  year: number;
  buyer: TopBuyer | null;
}

export interface TopSellingRide {
  rideId: string;
  name: string;
  ticketCount: number;
  netRevenue: number;
  status: ReportRideStatus;
}

export interface TopSellingRideReport {
  ride: TopSellingRide | null;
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

  dailyRevenue(date: string): Observable<DailyRevenueReport> {
    return this.http.get<DailyRevenueReport>('/api/reports/daily-revenue', {
      params: new HttpParams().set('date', date),
    });
  }

  monthlyRevenue(month: string, year: string): Observable<MonthlyRevenueReport> {
    return this.http.get<MonthlyRevenueReport>('/api/reports/monthly-revenue', {
      params: new HttpParams().set('month', month).set('year', year),
    });
  }

  operatorAssignments(): Observable<OperatorAssignmentsReport> {
    return this.http.get<OperatorAssignmentsReport>('/api/reports/operator-assignments');
  }

  topMonthlyBuyer(month: string, year: string): Observable<TopMonthlyBuyerReport> {
    return this.http.get<TopMonthlyBuyerReport>('/api/reports/top-monthly-buyer', {
      params: new HttpParams().set('month', month).set('year', year),
    });
  }

  topSellingRide(): Observable<TopSellingRideReport> {
    return this.http.get<TopSellingRideReport>('/api/reports/top-selling-ride');
  }
}
