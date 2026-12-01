import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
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

  it('employeeDirectory_createsEmployeeWithSelectedRides', async () => {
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
      {
        id: 'ride-2',
        name: 'Carrusel',
        description: null,
        ticketPrice: 80,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    setInputValue(fixture.nativeElement, '#employee-first-name', '  Grace  ');
    setInputValue(fixture.nativeElement, '#employee-last-name', '  Hopper  ');
    setInputValue(fixture.nativeElement, '#employee-document', '  EMP-001  ');
    setInputValue(fixture.nativeElement, '#employee-email', '  grace@example.com  ');
    setInputValue(fixture.nativeElement, '#employee-phone', '  555-0100  ');
    const rideCheckboxes = fixture.nativeElement.querySelectorAll(
      '[data-testid="ride-selector"] input[type="checkbox"]'
    ) as NodeListOf<HTMLInputElement>;
    rideCheckboxes[0].click();
    rideCheckboxes[1].click();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const createRequest = httpMock.expectOne({ method: 'POST', url: '/api/employees' });
    const payload = createRequest.request.body as {
      firstName: string;
      lastName: string;
      documentNumber: string;
      email: string;
      phone: string | null;
      role: string;
      rideIds: string[];
    };
    createRequest.flush({
      id: 'employee-1',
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
    });
    httpMock.expectOne('/api/employees').flush([
      {
        id: 'employee-1',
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
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(payload).toEqual({
      firstName: 'Grace',
      lastName: 'Hopper',
      documentNumber: 'EMP-001',
      email: 'grace@example.com',
      phone: '555-0100',
      role: 'RideOperator',
      rideIds: ['ride-1', 'ride-2'],
    });
    const row = fixture.nativeElement.querySelector('[data-testid="employee-row"]') as HTMLElement;
    expect(row.textContent).toContain('Grace Hopper');
    expect(row.textContent).toContain('Operador de atracciones');
    expect(row.textContent).toContain('Montaña Rusa');
    expect(row.textContent).toContain('Carrusel');
    httpMock.verify();
  });

  it('employeeDirectory_validatesRequiredFieldsAndEmailInSpanish', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [EmployeeDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(EmployeeDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/employees').flush([]);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const emptySubmitText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#employee-first-name', 'Grace');
    setInputValue(fixture.nativeElement, '#employee-last-name', 'Hopper');
    setInputValue(fixture.nativeElement, '#employee-document', 'EMP-001');
    setInputValue(fixture.nativeElement, '#employee-email', 'correo-invalido');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const invalidEmailText = fixture.nativeElement.textContent as string;

    // Assert
    expect(emptySubmitText).toContain('Ingresa el nombre del empleado.');
    expect(emptySubmitText).toContain('Ingresa el apellido del empleado.');
    expect(emptySubmitText).toContain('Ingresa el número de documento.');
    expect(emptySubmitText).toContain('Ingresa el correo electrónico.');
    expect(invalidEmailText).toContain('Ingresa un correo electrónico válido.');
    httpMock.expectNone({ method: 'POST', url: '/api/employees' });
    httpMock.verify();
  });

  it('employeeDirectory_editsEmployeeAndClearsRidesWhenRoleIsAdmin', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [EmployeeDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(EmployeeDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/employees').flush([
      {
        id: 'employee-1',
        firstName: 'Grace',
        lastName: 'Hopper',
        documentNumber: 'EMP-001',
        email: 'grace@example.com',
        phone: '555-0100',
        role: 'RideOperator',
        assignedRides: [{ rideId: 'ride-1', rideName: 'Montaña Rusa' }],
      },
    ]);
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: null,
        ticketPrice: 150,
        isActive: true,
      },
      {
        id: 'ride-2',
        name: 'Carrusel',
        description: null,
        ticketPrice: 80,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-employee"]'
    ) as HTMLButtonElement;

    // Act
    editButton.click();
    fixture.detectChanges();
    const firstNameInput = fixture.nativeElement.querySelector(
      '#employee-first-name'
    ) as HTMLInputElement;
    const roleSelect = fixture.nativeElement.querySelector('#employee-role') as HTMLSelectElement;
    const initialCheckboxes = fixture.nativeElement.querySelectorAll(
      '[data-testid="ride-selector"] input[type="checkbox"]'
    ) as NodeListOf<HTMLInputElement>;
    const prefilledFirstName = firstNameInput.value;
    const prefilledRole = roleSelect.value;
    const prefilledRideChecked = initialCheckboxes[0].checked;

    roleSelect.value = 'Admin';
    roleSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    const adminSelector = fixture.nativeElement.querySelector('[data-testid="ride-selector"]');
    roleSelect.value = 'RideOperator';
    roleSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    const resetCheckboxes = fixture.nativeElement.querySelectorAll(
      '[data-testid="ride-selector"] input[type="checkbox"]'
    ) as NodeListOf<HTMLInputElement>;
    const rideCheckedAfterReturn = resetCheckboxes[0].checked;

    roleSelect.value = 'Admin';
    roleSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const updateRequest = httpMock.expectOne({
      method: 'PUT',
      url: '/api/employees/employee-1',
    });
    const payload = updateRequest.request.body as {
      firstName: string;
      lastName: string;
      documentNumber: string;
      email: string;
      phone: string | null;
      role: string;
      rideIds: string[];
    };
    updateRequest.flush({
      id: 'employee-1',
      firstName: 'Grace',
      lastName: 'Hopper',
      documentNumber: 'EMP-001',
      email: 'grace@example.com',
      phone: '555-0100',
      role: 'Admin',
      assignedRides: [],
    });
    httpMock.expectOne('/api/employees').flush([
      {
        id: 'employee-1',
        firstName: 'Grace',
        lastName: 'Hopper',
        documentNumber: 'EMP-001',
        email: 'grace@example.com',
        phone: '555-0100',
        role: 'Admin',
        assignedRides: [],
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(prefilledFirstName).toBe('Grace');
    expect(prefilledRole).toBe('RideOperator');
    expect(prefilledRideChecked).toBe(true);
    expect(adminSelector).toBeNull();
    expect(rideCheckedAfterReturn).toBe(false);
    expect(payload).toEqual({
      firstName: 'Grace',
      lastName: 'Hopper',
      documentNumber: 'EMP-001',
      email: 'grace@example.com',
      phone: '555-0100',
      role: 'Admin',
      rideIds: [],
    });
    const row = fixture.nativeElement.querySelector('[data-testid="employee-row"]') as HTMLElement;
    expect(row.textContent).toContain('Administrador');
    expect(row.textContent).toContain('Sin asignaciones');
    httpMock.verify();
  });

  it('employeeDirectory_removesEmployeeAfterConfirmation', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [EmployeeDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(EmployeeDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/employees').flush([
      {
        id: 'employee-1',
        firstName: 'Grace',
        lastName: 'Hopper',
        documentNumber: 'EMP-001',
        email: 'grace@example.com',
        phone: '555-0100',
        role: 'RideOperator',
        assignedRides: [],
      },
    ]);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-employee"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/employees/employee-1' })
      .flush(null, { status: 204, statusText: 'No Content' });
    httpMock.expectOne('/api/employees').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar al empleado "Grace Hopper"?');
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="employee-row"]');
    expect(rows.length).toBe(0);
    httpMock.verify();
  });

  it('employeeDirectory_showsServerErrorMessage', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [EmployeeDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(EmployeeDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/employees').flush([]);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#employee-first-name', 'Grace');
    setInputValue(fixture.nativeElement, '#employee-last-name', 'Hopper');
    setInputValue(fixture.nativeElement, '#employee-document', 'EMP-001');
    setInputValue(fixture.nativeElement, '#employee-email', 'grace@example.com');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'POST', url: '/api/employees' })
      .flush({ title: 'Error' }, { status: 500, statusText: 'Internal Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('No se pudo guardar el empleado. Intenta nuevamente.');
    httpMock.expectNone('/api/employees');
    httpMock.verify();
  });
});

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
