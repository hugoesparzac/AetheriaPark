import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { rideOperatorGuard } from './ride-operator.guard';
import { AuthService } from './auth.service';

describe('rideOperatorGuard', () => {
  function evaluateGuard(): boolean | UrlTree {
    return TestBed.runInInjectionContext(() =>
      rideOperatorGuard(
        {} as ActivatedRouteSnapshot,
        {
          url: '/portal/check-in',
        } as RouterStateSnapshot
      )
    ) as boolean | UrlTree;
  }

  it('rideOperatorGuard_allowsRideOperator', () => {
    // Arrange
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
    });

    // Act
    const result = evaluateGuard();

    // Assert
    expect(result).toBe(true);
  });

  it('rideOperatorGuard_redirectsAdmin_toPortal', () => {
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
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
