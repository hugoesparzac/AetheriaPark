import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export type UserRole = 'Admin' | 'RideOperator';

export interface User {
  id: string;
  employeeId: string;
  employeeName: string;
  role: UserRole;
  username: string;
  isActive: boolean;
  lastLoginAt: string | null;
}

@Injectable({ providedIn: 'root' })
export class UserService {
  private readonly http = inject(HttpClient);

  list(): Observable<User[]> {
    return this.http.get<User[]>('/api/users');
  }
}
