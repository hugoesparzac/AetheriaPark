import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../../shared/pagination/paged-result';

export interface Ride {
  id: string;
  name: string;
  description: string | null;
  ticketPrice: number;
  isActive: boolean;
}

export interface RideOption {
  id: string;
  name: string;
  isActive: boolean;
}

export interface RideInput {
  name: string;
  description: string | null;
  ticketPrice: number;
  isActive: boolean;
}

export interface RideSchedule {
  id: string;
  rideId: string;
  dayOfWeek: number | null;
  startTime: string;
  endTime: string;
  slotDurationMinutes: number;
  slotCapacity: number;
}

export interface RideScheduleInput {
  dayOfWeek: number | null;
  startTime: string;
  endTime: string;
  slotDurationMinutes: number;
  slotCapacity: number;
}

@Injectable({ providedIn: 'root' })
export class RideService {
  private readonly http = inject(HttpClient);

  list(page: number, pageSize: number): Observable<PagedResult<Ride>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedResult<Ride>>('/api/rides', { params });
  }

  options(): Observable<RideOption[]> {
    return this.http.get<RideOption[]>('/api/rides/options');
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

  listSchedules(rideId: string): Observable<RideSchedule[]> {
    return this.http.get<RideSchedule[]>(`/api/rides/${rideId}/schedules`);
  }

  createSchedule(rideId: string, input: RideScheduleInput): Observable<RideSchedule> {
    return this.http.post<RideSchedule>(`/api/rides/${rideId}/schedules`, input);
  }

  updateSchedule(
    rideId: string,
    scheduleId: string,
    input: RideScheduleInput
  ): Observable<RideSchedule> {
    return this.http.put<RideSchedule>(`/api/rides/${rideId}/schedules/${scheduleId}`, input);
  }

  removeSchedule(rideId: string, scheduleId: string): Observable<void> {
    return this.http.delete<void>(`/api/rides/${rideId}/schedules/${scheduleId}`);
  }
}
