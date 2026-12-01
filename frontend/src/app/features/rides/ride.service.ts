import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface Ride {
  id: string;
  name: string;
  description: string | null;
  ticketPrice: number;
  isActive: boolean;
}

export interface RideInput {
  name: string;
  description: string | null;
  ticketPrice: number;
  isActive: boolean;
}

@Injectable({ providedIn: 'root' })
export class RideService {
  private readonly http = inject(HttpClient);

  list(): Observable<Ride[]> {
    return this.http.get<Ride[]>('/api/rides');
  }

  create(input: RideInput): Observable<Ride> {
    return this.http.post<Ride>('/api/rides', input);
  }

  update(id: string, input: RideInput): Observable<Ride> {
    return this.http.put<Ride>(`/api/rides/${id}`, input);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`/api/rides/${id}`);
  }
}
