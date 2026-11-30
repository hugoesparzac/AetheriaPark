import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { guestGuard } from './guest.guard';
import { AuthService } from './auth.service';

describe('guestGuard', () => {
  function evaluateGuard(): boolean | UrlTree {
    return TestBed.runInInjectionContext(() =>
      guestGuard({} as ActivatedRouteSnapshot, { url: '/login' } as RouterStateSnapshot)
    ) as boolean | UrlTree;
  }

  it('guestGuard_redirectsAuthenticatedUser_toPortal', () => {
    // Arrange
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    const result = evaluateGuard();

    // Assert
    expect(router.serializeUrl(result as UrlTree)).toBe('/portal');
  });

  it('guestGuard_allowsLogin_whenSessionIsMissing', () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });

    // Act
    const result = evaluateGuard();

    // Assert
    expect(result).toBe(true);
  });
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
