import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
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
});

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
