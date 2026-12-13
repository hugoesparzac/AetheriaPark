import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../../shared/pagination/paged-result';

export interface Buyer {
  id: string;
  firstName: string;
  lastName: string;
  documentNumber: string;
  email: string | null;
  phone: string | null;
}

export interface BuyerInput {
  firstName: string;
  lastName: string;
  documentNumber: string;
  email: string | null;
  phone: string | null;
}

@Injectable({ providedIn: 'root' })
export class BuyerService {
  private readonly http = inject(HttpClient);

  list(search: string | undefined, page: number, pageSize: number): Observable<PagedResult<Buyer>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    const normalizedSearch = search?.trim();
    if (normalizedSearch) {
      params = params.set('search', normalizedSearch);
    }
    return this.http.get<PagedResult<Buyer>>('/api/buyers', { params });
  }

  create(input: BuyerInput): Observable<Buyer> {
    return this.http.post<Buyer>('/api/buyers', input);
  }

  update(id: string, input: BuyerInput): Observable<Buyer> {
    return this.http.put<Buyer>(`/api/buyers/${id}`, input);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`/api/buyers/${id}`);
  }
}
