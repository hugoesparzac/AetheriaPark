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
      'Reportes',
    ]);
  });

  it('portalShell_showsMisAtracciones_forRideOperator', () => {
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
    expect(navigationLabels).toContain('Mis atracciones');
    expect(navigationLabels).not.toContain('Empleados');
  });

  it('portalShell_OmitsBuyersNavigation_ForRideOperators', () => {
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
    expect(navigationLabels).toEqual(['Resumen', 'Mis atracciones', 'Ventas', 'Check-in']);
    expect(navigationLabels).not.toContain('Compradores');
  });

  it('portalShell_AdminNavOmitsSales_OperatorNavShowsSales', () => {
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
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    // Act
    const adminLabels = Array.from(element.querySelectorAll('nav a')).map((link) =>
      link.textContent?.trim()
    );
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
    });
    fixture.detectChanges();
    const operatorLabels = Array.from(element.querySelectorAll('nav a')).map((link) =>
      link.textContent?.trim()
    );

    // Assert
    expect(adminLabels).not.toContain('Ventas');
    expect(operatorLabels).toContain('Ventas');
  });

  it('portalShell_mobileMenu_listsNavigationAndSignsOut', async () => {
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
    const toggle = fixture.nativeElement.querySelector(
      'button[aria-label="Abrir menú"]'
    ) as HTMLButtonElement;

    // Act
    toggle.click();
    fixture.detectChanges();
    const mobileMenu = fixture.nativeElement.querySelector('#mobile-menu') as HTMLElement;
    const mobileLinks = Array.from(mobileMenu.querySelectorAll('a')).map((link) =>
      link.textContent?.trim()
    );
    const expanded = toggle.getAttribute('aria-expanded');
    const toggleLabel = toggle.getAttribute('aria-label');
    const signOutButton = mobileMenu.querySelector('button') as HTMLButtonElement;
    signOutButton.click();
    await fixture.whenStable();

    // Assert
    expect(expanded).toBe('true');
    expect(toggleLabel).toBe('Cerrar menú');
    expect(mobileLinks).toEqual([
      'Resumen',
      'Empleados',
      'Usuarios',
      'Atracciones',
      'Compradores',
      'Reportes',
    ]);
    expect(mobileMenu.textContent).toContain('Cerrar sesión');
    expect(authService.isAuthenticated()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login']);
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
