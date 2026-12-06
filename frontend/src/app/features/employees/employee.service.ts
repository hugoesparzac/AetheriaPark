import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../../shared/pagination/paged-result';

export interface EmployeeRide {
  rideId: string;
  rideName: string;
}

export interface Employee {
  id: string;
  firstName: string;
  lastName: string;
  documentNumber: string;
  email: string;
  phone: string | null;
  role: 'Admin' | 'RideOperator';
  assignedRides: EmployeeRide[];
}

export interface EmployeeInput {
  firstName: string;
  lastName: string;
  documentNumber: string;
  email: string;
  phone: string | null;
  role: 'Admin' | 'RideOperator';
  rideIds: string[];
}

@Injectable({ providedIn: 'root' })
export class EmployeeService {
  private readonly http = inject(HttpClient);

  list(page: number, pageSize: number): Observable<PagedResult<Employee>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedResult<Employee>>('/api/employees', { params });
  }

  create(input: EmployeeInput): Observable<Employee> {
    return this.http.post<Employee>('/api/employees', input);
  }

  update(id: string, input: EmployeeInput): Observable<Employee> {
    return this.http.put<Employee>(`/api/employees/${id}`, input);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`/api/employees/${id}`);
  }
}
