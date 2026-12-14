import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, vi } from 'vitest';
import { routes } from './app.routes';
import { adminGuard } from './core/auth/admin.guard';
import { AuthService } from './core/auth/auth.service';
import { rideOperatorGuard } from './core/auth/ride-operator.guard';
import { BuyerDirectory } from './features/buyers/buyer-directory';
import { CheckInWorkspace } from './features/check-in/check-in-workspace';
import { ReportsWorkspace } from './features/reports/reports-workspace';
import { UserDirectory } from './features/users/user-directory';

describe('portal routes', () => {
  afterEach(() => vi.restoreAllMocks());

  it('portalRidesRoute_allowsRideOperatorAndAdmin', async () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideRouter(routes)],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const expiresAt = Math.floor(Date.now() / 1000) + 60;
    authService.signIn({
      token: createTokenWithExpiry(expiresAt),
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
    });

    // Act
    await router.navigateByUrl('/portal/rides');
    const operatorPath = router.url;
    authService.signIn({
      token: createTokenWithExpiry(expiresAt),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
    await router.navigateByUrl('/portal/rides');
    const allowedPath = router.url;

    // Assert
    expect(operatorPath).toBe('/portal/rides');
    expect(allowedPath).toBe('/portal/rides');
  });

  it('appRoutes_usersPath_UsesUserDirectory_BehindAdminGuard', () => {
    // Arrange
    const portalRoute = routes.find((route) => route.path === 'portal');

    // Act
    const usersRoute = portalRoute?.children?.find((route) => route.path === 'users');

    // Assert
    expect(usersRoute?.component).toBe(UserDirectory);
    expect(usersRoute?.canActivate).toContain(adminGuard);
  });

  it('portalUsersRoute_deniesGuestsAndRideOperators_andAllowsAdmin', async () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideRouter(routes)],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const token = createTokenWithExpiry(Math.floor(Date.now() / 1000) + 60);

    // Act
    await router.navigateByUrl('/portal/users');
    const guestPath = router.url;
    authService.signIn({ token, employeeName: 'Grace Hopper', role: 'RideOperator' });
    await router.navigateByUrl('/portal/users');
    const deniedPath = router.url;
    authService.signIn({ token, employeeName: 'Ada Lovelace', role: 'Admin' });
    await router.navigateByUrl('/portal/users');
    const allowedPath = router.url;

    // Assert
    expect(guestPath).toBe('/login');
    expect(deniedPath).toBe('/portal/overview');
    expect(allowedPath).toBe('/portal/users');
  });

  it('appRoutes_GuardsBuyersRouteWithAdminGuard', async () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideRouter(routes)],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const token = createTokenWithExpiry(Math.floor(Date.now() / 1000) + 60);
    const portalRoute = routes.find((route) => route.path === 'portal');
    const buyersRoute = portalRoute?.children?.find((route) => route.path === 'buyers');

    // Act
    await router.navigateByUrl('/portal/buyers');
    const guestPath = router.url;
    authService.signIn({ token, employeeName: 'Grace Hopper', role: 'RideOperator' });
    await router.navigateByUrl('/portal/buyers');
    const deniedPath = router.url;
    authService.signIn({ token, employeeName: 'Ada Lovelace', role: 'Admin' });
    await router.navigateByUrl('/portal/buyers');
    const allowedPath = router.url;

    // Assert
    expect(buyersRoute?.component).toBe(BuyerDirectory);
    expect(buyersRoute?.canActivate).toContain(adminGuard);
    expect(guestPath).toBe('/login');
    expect(deniedPath).toBe('/portal/overview');
    expect(allowedPath).toBe('/portal/buyers');
  });

  it('portalSalesRoute_deniesGuestsAndAdmins_andAllowsRideOperator', async () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideRouter(routes)],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const token = createTokenWithExpiry(Math.floor(Date.now() / 1000) + 60);
    const portalRoute = routes.find((route) => route.path === 'portal');
    const salesRoute = portalRoute?.children?.find((route) => route.path === 'sales');

    // Act
    await router.navigateByUrl('/portal/sales');
    const guestPath = router.url;
    authService.signIn({ token, employeeName: 'Ada Lovelace', role: 'Admin' });
    await router.navigateByUrl('/portal/sales');
    const adminPath = router.url;
    authService.signIn({ token, employeeName: 'Grace Hopper', role: 'RideOperator' });
    await router.navigateByUrl('/portal/sales');
    const operatorPath = router.url;

    // Assert
    expect(salesRoute?.canActivate).toContain(rideOperatorGuard);
    expect(guestPath).toBe('/login');
    expect(adminPath).toBe('/portal/overview');
    expect(operatorPath).toBe('/portal/sales');
  });

  it('appRoutes_CheckInRouteUsesCheckInWorkspaceBehindRideOperatorGuard', async () => {
    // Arrange
    const portalRoute = routes.find((route) => route.path === 'portal');
    const checkInRoute = portalRoute?.children?.find((route) => route.path === 'check-in');

    // Act
    const loadedComponent = await checkInRoute?.loadComponent?.();

    // Assert
    expect(loadedComponent).toBe(CheckInWorkspace);
    expect(checkInRoute?.canActivate).toContain(rideOperatorGuard);
  });

  it('reportsRoute_deniesGuestsAndRideOperators_allowsAdmin_andLazyLoadsWorkspace', async () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const httpMock = TestBed.inject(HttpTestingController);
    const token = createTokenWithExpiry(Math.floor(Date.now() / 1000) + 60);
    const portalRoute = routes.find((route) => route.path === 'portal');
    const reportsRoute = portalRoute?.children?.find((route) => route.path === 'reports');

    // Act
    await router.navigateByUrl('/portal/reports');
    const guestPath = router.url;
    authService.signIn({ token, employeeName: 'Grace Hopper', role: 'RideOperator' });
    await router.navigateByUrl('/portal/reports');
    const deniedPath = router.url;
    authService.signIn({ token, employeeName: 'Ada Lovelace', role: 'Admin' });
    await router.navigateByUrl('/portal/reports');
    const allowedPath = router.url;
    const loadedComponent = await reportsRoute?.loadComponent?.();

    // Assert
    expect(reportsRoute?.canActivate).toContain(adminGuard);
    expect(loadedComponent).toBe(ReportsWorkspace);
    expect(guestPath).toBe('/login');
    expect(deniedPath).toBe('/portal/overview');
    expect(allowedPath).toBe('/portal/reports');
    httpMock.verify();
  });

  it('portalRoutes_redirectToLogin_whenSessionExpiresBetweenChildRoutes', async () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideRouter(routes)],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const now = Date.now();
    authService.signIn({
      token: createTokenWithExpiry(Math.floor(now / 1000) + 60),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });

    // Act
    await router.navigateByUrl('/portal/overview');
    const initialPath = router.url;
    vi.spyOn(Date, 'now').mockReturnValue(now + 120_000);
    await router.navigateByUrl('/portal/rides');
    const pathAfterExpiry = router.url;

    // Assert
    expect(initialPath).toBe('/portal/overview');
    expect(pathAfterExpiry).toBe('/login');
    expect(authService.session()).toBeNull();
  });
});

function createTokenWithExpiry(exp: number): string {
  const payload = btoa(JSON.stringify({ exp }));
  return `header.${payload}.signature`;
}
