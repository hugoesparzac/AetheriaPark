import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { authGuard } from './auth.guard';
import { AuthService } from './auth.service';

describe('authGuard', () => {
  beforeEach(() => localStorage.clear());

  function evaluateGuard(): boolean | UrlTree {
    return TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/portal' } as RouterStateSnapshot)
    ) as boolean | UrlTree;
  }

  it('authGuard_redirectsToLogin_whenSessionIsMissingOrExpired', () => {
    // Arrange
    TestBed.configureTestingModule({
      providers: [provideRouter([])],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);

    // Act
    const missingSessionResult = evaluateGuard();

    // Assert
    expect(missingSessionResult).toBeInstanceOf(UrlTree);
    expect(router.serializeUrl(missingSessionResult as UrlTree)).toBe('/login');

    // Arrange
    const expiredToken = createExpiredToken();
    authService.signIn({
      token: expiredToken,
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    const expiredSessionResult = evaluateGuard();

    // Assert
    expect(expiredSessionResult).toBeInstanceOf(UrlTree);
    expect(router.serializeUrl(expiredSessionResult as UrlTree)).toBe('/login');
  });
  it('authGuard_allowsProtectedRoute_whenSessionIsValid', () => {
    // Arrange
    TestBed.configureTestingModule({
      providers: [provideRouter([])],
    });
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    const result = evaluateGuard();

    // Assert
    expect(result).toBe(true);
  });
});

function createExpiredToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) - 60 }));
  return `header.${payload}.signature`;
}

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
