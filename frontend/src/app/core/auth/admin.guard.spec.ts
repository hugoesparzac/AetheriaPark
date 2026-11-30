import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { adminGuard } from './admin.guard';
import { AuthService } from './auth.service';

describe('adminGuard', () => {
  function evaluateGuard(): boolean | UrlTree {
    return TestBed.runInInjectionContext(() =>
      adminGuard({} as ActivatedRouteSnapshot, { url: '/portal/admin' } as RouterStateSnapshot)
    ) as boolean | UrlTree;
  }

  it('adminGuard_redirectsRideOperator_fromAdminRoutes', () => {
    // Arrange
    TestBed.configureTestingModule({
      providers: [provideRouter([])],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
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
