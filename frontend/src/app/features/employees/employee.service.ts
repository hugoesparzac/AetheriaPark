import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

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

@Injectable({ providedIn: 'root' })
export class EmployeeService {
  private readonly http = inject(HttpClient);

  list(): Observable<Employee[]> {
    return this.http.get<Employee[]>('/api/employees');
  }
}
