import { TestBed } from '@angular/core/testing';
import { AuthService } from './auth.service';

describe('AuthService', () => {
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
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}

function createExpiredToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) - 60 }));
  return `header.${payload}.signature`;
}
