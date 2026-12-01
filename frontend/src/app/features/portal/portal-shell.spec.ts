import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { vi } from 'vitest';
import { AuthService } from '../../core/auth/auth.service';
import { PortalShell } from './portal-shell';

describe('PortalShell', () => {
  it('portalShell_rendersEmployeeNameRoleAndAdminNavigation', () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [PortalShell],
      providers: [provideHttpClient(), provideRouter([])],
    });
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
    const fixture = TestBed.createComponent(PortalShell);

    // Act
    fixture.detectChanges();

    // Assert
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Ada Lovelace');
    expect(element.textContent).toContain('Administrador');
    const navigationLabels = Array.from(element.querySelectorAll('nav a')).map((link) =>
      link.textContent?.trim()
    );
    expect(navigationLabels).toEqual([
      'Resumen',
      'Empleados',
      'Usuarios',
      'Atracciones',
      'Compradores',
      'Ventas',
      'Reportes',
    ]);
  });

  it('portalShell_omitsRideCatalogLink_forRideOperator', () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [PortalShell],
      providers: [provideHttpClient(), provideRouter([])],
    });
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
    });
    const fixture = TestBed.createComponent(PortalShell);

    // Act
    fixture.detectChanges();

    // Assert
    const element = fixture.nativeElement as HTMLElement;
    const navigationLabels = Array.from(element.querySelectorAll('nav a')).map((link) =>
      link.textContent?.trim()
    );
    expect(navigationLabels).toEqual(['Resumen', 'Compradores', 'Ventas', 'Check-in']);
  });

  it('portalShell_signOut_clearsSessionAndRedirectsToLogin', async () => {
    // Arrange
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [PortalShell],
      providers: [provideHttpClient(), provideRouter([])],
    });
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
    const fixture = TestBed.createComponent(PortalShell);
    fixture.detectChanges();
    const signOutButton = fixture.nativeElement.querySelector(
      'button[aria-label="Cerrar sesión"]'
    ) as HTMLButtonElement;

    // Act
    signOutButton.click();
    await fixture.whenStable();

    // Assert
    expect(authService.isAuthenticated()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
