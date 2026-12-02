import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { UserDirectory } from './user-directory';

describe('UserDirectory', () => {
  it('userDirectory_rendersAccountRows_WithEmployeeRoleUsernameStatusAndLastSignIn_NoPasswordData', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    const request = httpMock.expectOne('/api/users');
    request.flush([
      {
        id: 'user-1',
        employeeId: 'employee-1',
        employeeName: 'Ada Lovelace',
        role: 'Admin',
        username: 'ada.admin',
        isActive: true,
        lastLoginAt: '2026-12-01T10:15:00',
      },
      {
        id: 'user-2',
        employeeId: 'employee-2',
        employeeName: 'Grace Hopper',
        role: 'RideOperator',
        username: 'grace.op',
        isActive: false,
        lastLoginAt: null,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(request.request.method).toBe('GET');
    const rows = fixture.nativeElement.querySelectorAll(
      '[data-testid="user-row"]'
    ) as NodeListOf<HTMLElement>;
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Ada Lovelace');
    expect(rows[0].textContent).toContain('Administrador');
    expect(rows[0].textContent).toContain('ada.admin');
    expect(rows[0].textContent).toContain('Activa');
    expect(rows[0].textContent).toContain('01/12/2026');
    expect(rows[1].textContent).toContain('Grace Hopper');
    expect(rows[1].textContent).toContain('Operador de atracciones');
    expect(rows[1].textContent).toContain('grace.op');
    expect(rows[1].textContent).toContain('Inactiva');
    expect(rows[1].textContent).toContain('Sin ingresos');
    const content = fixture.nativeElement.textContent as string;
    expect(content.toLowerCase()).not.toContain('password');
    httpMock.verify();
  });
});
