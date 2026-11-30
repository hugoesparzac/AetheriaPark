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
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
