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

export interface UserUpdateInput {
  username: string;
  password: string | null;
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

  update(id: string, input: UserUpdateInput): Observable<User> {
    return this.http.put<User>(`/api/users/${id}`, input);
  }

  updateStatus(id: string, isActive: boolean): Observable<User> {
    return this.http.patch<User>(`/api/users/${id}/status`, { isActive });
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`/api/users/${id}`);
  }
}
