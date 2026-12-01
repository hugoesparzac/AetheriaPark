import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { EmployeeDirectory } from './employee-directory';

describe('EmployeeDirectory', () => {
  it('employeeDirectory_rendersEmployeeDetailsRoleAndAssignedRides', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [EmployeeDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(EmployeeDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    const request = httpMock.expectOne('/api/employees');
    request.flush([
      {
        id: 'employee-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'ADMIN-001',
        email: 'admin@aetheria.park',
        phone: null,
        role: 'Admin',
        assignedRides: [],
      },
      {
        id: 'employee-2',
        firstName: 'Grace',
        lastName: 'Hopper',
        documentNumber: 'EMP-001',
        email: 'grace@example.com',
        phone: '555-0100',
        role: 'RideOperator',
        assignedRides: [
          { rideId: 'ride-1', rideName: 'Montaña Rusa' },
          { rideId: 'ride-2', rideName: 'Carrusel' },
        ],
      },
    ]);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(request.request.method).toBe('GET');
    const rows = fixture.nativeElement.querySelectorAll(
      '[data-testid="employee-row"]'
    ) as NodeListOf<HTMLElement>;
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Ada Lovelace');
    expect(rows[0].textContent).toContain('ADMIN-001');
    expect(rows[0].textContent).toContain('admin@aetheria.park');
    expect(rows[0].textContent).toContain('Administrador');
    expect(rows[0].textContent).toContain('Sin asignaciones');
    expect(rows[1].textContent).toContain('Grace Hopper');
    expect(rows[1].textContent).toContain('EMP-001');
    expect(rows[1].textContent).toContain('grace@example.com');
    expect(rows[1].textContent).toContain('555-0100');
    expect(rows[1].textContent).toContain('Operador de atracciones');
    expect(rows[1].textContent).toContain('Montaña Rusa');
    expect(rows[1].textContent).toContain('Carrusel');
    httpMock.verify();
  });

  it('employeeDirectory_showsRideSelectorOnlyForRideOperator', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [EmployeeDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(EmployeeDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/employees').flush([]);
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: null,
        ticketPrice: 150,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const roleSelect = fixture.nativeElement.querySelector('#employee-role') as HTMLSelectElement;
    const initialSelector = fixture.nativeElement.querySelector(
      '[data-testid="ride-selector"]'
    ) as HTMLElement | null;

    // Act
    roleSelect.value = 'Admin';
    roleSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    const adminSelector = fixture.nativeElement.querySelector('[data-testid="ride-selector"]');
    roleSelect.value = 'RideOperator';
    roleSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    const operatorSelector = fixture.nativeElement.querySelector(
      '[data-testid="ride-selector"]'
    ) as HTMLElement | null;

    // Assert
    expect(initialSelector).not.toBeNull();
    expect(initialSelector?.textContent).toContain('Montaña Rusa');
    expect(adminSelector).toBeNull();
    expect(operatorSelector).not.toBeNull();
    expect(operatorSelector?.textContent).toContain('Montaña Rusa');
    httpMock.verify();
  });
});
