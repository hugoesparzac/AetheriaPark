import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, vi } from 'vitest';
import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';

describe('portal routes', () => {
  afterEach(() => vi.restoreAllMocks());

  it('portalRidesRoute_deniesRideOperator_andAllowsAdmin', async () => {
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
    const deniedPath = router.url;
    authService.signIn({
      token: createTokenWithExpiry(expiresAt),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
    await router.navigateByUrl('/portal/rides');
    const allowedPath = router.url;

    // Assert
    expect(deniedPath).toBe('/portal/overview');
    expect(allowedPath).toBe('/portal/rides');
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
