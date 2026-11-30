import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { vi } from 'vitest';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('authInterceptor', () => {
  it('authInterceptor_attachesBearerToken_whenSessionIsValid', () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate: vi.fn() } },
      ],
    });
    const authService = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpClient);
    const httpMock = TestBed.inject(HttpTestingController);
    const token = createValidToken();
    authService.signIn({
      token,
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    http.get('/api/auth/me').subscribe();
    const request = httpMock.expectOne('/api/auth/me');

    // Assert
    expect(request.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
    request.flush({});
    httpMock.verify();
  });

  it('authInterceptor_signsOutAndRedirects_whenApiReturns401', () => {
    // Arrange
    localStorage.clear();
    const navigate = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });
    const authService = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpClient);
    const httpMock = TestBed.inject(HttpTestingController);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    http.get('/api/auth/me').subscribe({ error: () => undefined });
    const request = httpMock.expectOne('/api/auth/me');
    request.flush(null, { status: 401, statusText: 'Unauthorized' });

    // Assert
    expect(authService.isAuthenticated()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login']);
    httpMock.verify();
  });

  it('authInterceptor_keepsSession_whenLoginReturns401', () => {
    // Arrange
    localStorage.clear();
    const navigate = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });
    const authService = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpClient);
    const httpMock = TestBed.inject(HttpTestingController);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    http.post('/api/auth/login', {}).subscribe({ error: () => undefined });
    const request = httpMock.expectOne('/api/auth/login');
    request.flush(null, { status: 401, statusText: 'Unauthorized' });

    // Assert
    expect(authService.isAuthenticated()).toBe(true);
    expect(navigate).not.toHaveBeenCalled();
    httpMock.verify();
  });
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
