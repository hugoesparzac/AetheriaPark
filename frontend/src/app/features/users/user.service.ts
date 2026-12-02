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

export interface UserCreateInput {
  employeeId: string;
  username: string;
  password: string;
  isActive: boolean;
}

@Injectable({ providedIn: 'root' })
export class UserService {
  private readonly http = inject(HttpClient);

  list(): Observable<User[]> {
    return this.http.get<User[]>('/api/users');
  }

  create(input: UserCreateInput): Observable<User> {
    return this.http.post<User>('/api/users', input);
  }
}
