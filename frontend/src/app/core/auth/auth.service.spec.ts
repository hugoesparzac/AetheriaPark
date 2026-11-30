import { TestBed } from '@angular/core/testing';
import { afterEach, vi } from 'vitest';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  afterEach(() => vi.useRealTimers());
  it('authService_restoresValidSession_fromLocalStorage', () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({});
    const authService = TestBed.inject(AuthService);
    const validToken = createValidToken();
    authService.signIn({
      token: validToken,
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({});

    // Act
    const restoredSession = TestBed.inject(AuthService);

    // Assert
    expect(restoredSession.isAuthenticated()).toBe(true);
    expect(restoredSession.session()).toEqual({
      token: validToken,
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
  });
  it('authService_discardsExpiredSession', () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({});
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createExpiredToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({});

    // Act
    const restoredSession = TestBed.inject(AuthService);

    // Assert
    expect(restoredSession.session()).toBeNull();
    expect(restoredSession.isAuthenticated()).toBe(false);
  });

  it('authService_rejectsSession_afterTokenExpiry', () => {
    // Arrange
    localStorage.clear();
    vi.useFakeTimers();
    vi.setSystemTime(new Date(0));
    TestBed.configureTestingModule({});
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createTokenWithExpiry(60),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    const authenticatedBeforeExpiry = authService.isAuthenticated();
    vi.setSystemTime(new Date(120_000));
    const authenticatedAfterExpiry = authService.isAuthenticated();

    // Assert
    expect(authenticatedBeforeExpiry).toBe(true);
    expect(authenticatedAfterExpiry).toBe(false);
    expect(authService.session()).toBeNull();
    expect(localStorage.getItem('aetheriapark.auth.session')).toBeNull();
  });
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}

function createExpiredToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) - 60 }));
  return `header.${payload}.signature`;
}

function createTokenWithExpiry(exp: number): string {
  const payload = btoa(JSON.stringify({ exp }));
  return `header.${payload}.signature`;
}
