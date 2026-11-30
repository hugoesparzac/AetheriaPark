import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';

export interface AuthSession {
  token: string;
  employeeName: string;
  role: string;
}

export interface SignInCredentials {
  username: string;
  password: string;
}

const STORAGE_KEY = 'aetheriapark.auth.session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly _session = signal<AuthSession | null>(readSession());
  readonly session = this._session.asReadonly();

  isAuthenticated(): boolean {
    const session = this._session();
    if (session === null) {
      return false;
    }

    if (isExpired(session.token)) {
      this.signOut();
      return false;
    }

    return true;
  }

  isAdmin(): boolean {
    return this.isAuthenticated() && this._session()?.role === 'Admin';
  }

  login(credentials: SignInCredentials): Observable<AuthSession> {
    return this.http
      .post<AuthSession>('/api/auth/login', credentials)
      .pipe(tap((session) => this.signIn(session)));
  }

  signIn(session: AuthSession): void {
    this._session.set(session);
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  }

  signOut(): void {
    this._session.set(null);
    localStorage.removeItem(STORAGE_KEY);
  }
}

function readSession(): AuthSession | null {
  const raw = localStorage.getItem(STORAGE_KEY);
  if (!raw) {
    return null;
  }

  try {
    const session = JSON.parse(raw) as AuthSession;
    if (isExpired(session.token)) {
      localStorage.removeItem(STORAGE_KEY);
      return null;
    }

    return session;
  } catch {
    localStorage.removeItem(STORAGE_KEY);
    return null;
  }
}

function isExpired(token: string): boolean {
  const payload = token.split('.')[1];
  if (!payload) {
    return true;
  }

  try {
    const normalized = payload.replace(/-/g, '+').replace(/_/g, '/');
    const decoded = JSON.parse(atob(normalized)) as { exp?: number };
    return typeof decoded.exp !== 'number' || decoded.exp * 1000 <= Date.now();
  } catch {
    return true;
  }
}
