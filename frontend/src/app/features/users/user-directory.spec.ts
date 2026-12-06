import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { paged } from '../../shared/pagination/paged-result.spec-helper';
import { afterEach, vi } from 'vitest';
import { UserDirectory } from './user-directory';

const EMPLOYEES = [
  {
    id: 'employee-1',
    firstName: 'Ada',
    lastName: 'Lovelace',
    documentNumber: 'ADMIN-001',
    email: 'ada@aetheria.park',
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
    phone: null,
    role: 'RideOperator',
    assignedRides: [],
  },
  {
    id: 'employee-3',
    firstName: 'Alan',
    lastName: 'Turing',
    documentNumber: 'EMP-002',
    email: 'alan@example.com',
    phone: null,
    role: 'RideOperator',
    assignedRides: [],
  },
];

const EMPLOYEE_OPTIONS = EMPLOYEES.map(({ id, firstName, lastName, role }) => ({
  id,
  name: `${firstName} ${lastName}`,
  role,
}));

describe('UserDirectory', () => {
  afterEach(() => vi.restoreAllMocks());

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
    const request = httpMock.expectOne('/api/users?page=1&pageSize=10');
    request.flush(
      paged([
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
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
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

  it('userDirectory_createForm_OffersOnlyEligibleEmployees_TrimsUsername_AndShowsSpanishComplexityErrors', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-1',
          employeeId: 'employee-1',
          employeeName: 'Ada Lovelace',
          role: 'Admin',
          username: 'ada.admin',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock
      .expectOne('/api/users/available-employees')
      .flush(EMPLOYEE_OPTIONS.filter((employee) => employee.id !== 'employee-1'));
    await fixture.whenStable();
    fixture.detectChanges();
    const employeeSelect = fixture.nativeElement.querySelector(
      '#user-employee'
    ) as HTMLSelectElement;
    const optionValues = Array.from(employeeSelect.options).map((option) => option.value);

    // Act
    expect(optionValues).not.toContain('employee-1');
    expect(optionValues).toContain('employee-2');
    expect(optionValues).toContain('employee-3');
    employeeSelect.value = 'employee-2';
    employeeSelect.dispatchEvent(new Event('change'));
    setInputValue(fixture.nativeElement, '#user-username', '  grace.admin  ');
    setInputValue(fixture.nativeElement, '#user-password', 'abcdefg1!');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const invalidText = fixture.nativeElement.textContent as string;
    httpMock.expectNone({ method: 'POST', url: '/api/users' });

    setInputValue(fixture.nativeElement, '#user-password', 'Segura1!');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const createRequest = httpMock.expectOne({ method: 'POST', url: '/api/users' });
    const payload = createRequest.request.body as {
      employeeId: string;
      username: string;
      password: string;
      isActive: boolean;
    };
    createRequest.flush({
      id: 'user-2',
      employeeId: 'employee-2',
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
      username: 'grace.admin',
      isActive: true,
      lastLoginAt: null,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('#user-employee')).toBeNull();
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-1',
          employeeId: 'employee-1',
          employeeName: 'Ada Lovelace',
          role: 'Admin',
          username: 'ada.admin',
          isActive: true,
          lastLoginAt: null,
        },
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.admin',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(invalidText).toContain('La contraseña debe incluir al menos una letra mayúscula.');
    expect(payload).toEqual({
      employeeId: 'employee-2',
      username: 'grace.admin',
      password: 'Segura1!',
      isActive: true,
    });
    const rows = fixture.nativeElement.querySelectorAll(
      '[data-testid="user-row"]'
    ) as NodeListOf<HTMLElement>;
    const createdRow = Array.from(rows).find((row) => row.textContent?.includes('Grace Hopper'));
    expect(createdRow).toBeDefined();
    expect(createdRow?.textContent).toContain('grace.admin');
    const status = fixture.nativeElement.querySelector('[role="status"]') as HTMLElement | null;
    expect(status?.textContent).toContain('Cuenta de acceso creada.');
    httpMock.verify();
  });

  it('userDirectory_paginatesDirectoryAndChangesPageSize', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const users = Array.from({ length: 10 }, (_, index) => ({
      id: `user-${index}`,
      employeeId: `employee-${index}`,
      employeeName: `User ${index}`,
      role: 'RideOperator' as const,
      username: `user${index}`,
      isActive: true,
      lastLoginAt: null,
    }));
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged(users, 1, 10, 25));
    httpMock.expectOne('/api/users/available-employees').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const next = Array.from(fixture.nativeElement.querySelectorAll('.pagination button')).find(
      (button) => (button as HTMLElement).textContent?.includes('Siguiente')
    ) as HTMLButtonElement;

    // Act
    next.click();
    await fixture.whenStable();
    httpMock.expectOne('/api/users?page=2&pageSize=10').flush(paged(users, 2, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();
    const pageTwoText = fixture.nativeElement.textContent as string;
    const select = fixture.nativeElement.querySelector('.pagination select') as HTMLSelectElement;
    select.value = '30';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    httpMock.expectOne('/api/users?page=1&pageSize=30').flush(paged(users, 1, 30, 25));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(pageTwoText).toContain('Mostrando 11–20 de 25');
    expect(pageTwoText).toContain('Página 2 de 3');
    expect(fixture.nativeElement.querySelector('.pagination')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Mostrando 1–25 de 25');
    expect(fixture.nativeElement.textContent).toContain('Página 1 de 1');
    httpMock.verify();
  });

  it('userDirectory_resetsPageAndAnnouncesCreate', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const users = Array.from({ length: 10 }, (_, index) => ({
      id: `user-${index}`,
      employeeId: `employee-${index}`,
      employeeName: `User ${index}`,
      role: 'RideOperator' as const,
      username: `user${index}`,
      isActive: true,
      lastLoginAt: null,
    }));
    const employeeOptions = [
      { id: 'employee-new', name: 'Grace Hopper', role: 'RideOperator' as const },
    ];
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged(users, 1, 10, 25));
    httpMock.expectOne('/api/users/available-employees').flush(employeeOptions);
    await fixture.whenStable();
    fixture.detectChanges();
    const next = Array.from(fixture.nativeElement.querySelectorAll('.pagination button')).find(
      (button) => (button as HTMLElement).textContent?.includes('Siguiente')
    ) as HTMLButtonElement;
    next.click();
    await fixture.whenStable();
    httpMock.expectOne('/api/users?page=2&pageSize=10').flush(paged(users, 2, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();
    const employeeSelect = fixture.nativeElement.querySelector(
      '#user-employee'
    ) as HTMLSelectElement;
    employeeSelect.value = 'employee-new';
    employeeSelect.dispatchEvent(new Event('change'));
    setInputValue(fixture.nativeElement, '#user-username', 'grace.new');
    setInputValue(fixture.nativeElement, '#user-password', 'Segura1!');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/users' }).flush({
      id: 'user-new',
      employeeId: 'employee-new',
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
      username: 'grace.new',
      isActive: true,
      lastLoginAt: null,
    });
    httpMock.expectOne('/api/users/available-employees').flush([]);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged(users, 1, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Cuenta de acceso creada.');
    expect(text).toContain('Página 1 de 3');
    httpMock.verify();
  });

  it('userDirectory_updatesUsernameAndOptionalPassword_KeepingEmployeeFixed', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-user"]'
    ) as HTMLButtonElement;

    // Act
    editButton.click();
    fixture.detectChanges();
    const employeeSelect = fixture.nativeElement.querySelector('#user-employee');
    const fixedEmployee = fixture.nativeElement.querySelector(
      '[data-testid="fixed-employee"]'
    ) as HTMLElement | null;
    const usernameInput = fixture.nativeElement.querySelector('#user-username') as HTMLInputElement;
    const passwordInput = fixture.nativeElement.querySelector('#user-password') as HTMLInputElement;
    const prefilledUsername = usernameInput.value;
    const prefilledPassword = passwordInput.value;
    setInputValue(fixture.nativeElement, '#user-username', '  grace.updated  ');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const keepPasswordRequest = httpMock.expectOne({
      method: 'PUT',
      url: '/api/users/user-2',
    });
    const keepPasswordPayload = keepPasswordRequest.request.body as {
      username: string;
      password: string | null;
      isActive: boolean;
      employeeId?: string;
    };
    keepPasswordRequest.flush({
      id: 'user-2',
      employeeId: 'employee-2',
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
      username: 'grace.updated',
      isActive: true,
      lastLoginAt: null,
    });
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.updated',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    const updatedEditButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-user"]'
    ) as HTMLButtonElement;
    updatedEditButton.click();
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#user-password', 'NuevaSegura1!');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const replacePasswordRequest = httpMock.expectOne({
      method: 'PUT',
      url: '/api/users/user-2',
    });
    const replacePasswordPayload = replacePasswordRequest.request.body as {
      username: string;
      password: string | null;
      isActive: boolean;
    };
    replacePasswordRequest.flush({
      id: 'user-2',
      employeeId: 'employee-2',
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
      username: 'grace.updated',
      isActive: true,
      lastLoginAt: null,
    });
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.updated',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(employeeSelect).toBeNull();
    expect(fixedEmployee?.textContent).toContain('Grace Hopper');
    expect(prefilledUsername).toBe('grace.op');
    expect(prefilledPassword).toBe('');
    expect(keepPasswordPayload).toEqual({
      username: 'grace.updated',
      password: null,
      isActive: true,
    });
    expect(keepPasswordPayload.employeeId).toBeUndefined();
    expect(replacePasswordPayload).toEqual({
      username: 'grace.updated',
      password: 'NuevaSegura1!',
      isActive: true,
    });
    const row = fixture.nativeElement.querySelector('[data-testid="user-row"]') as HTMLElement;
    expect(row.textContent).toContain('grace.updated');
    httpMock.verify();
  });

  it('userDirectory_togglesStatus_AndShowsSpanishServerError', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const toggleButton = fixture.nativeElement.querySelector(
      '[data-testid="toggle-user"]'
    ) as HTMLButtonElement;

    // Act
    toggleButton.click();
    await fixture.whenStable();
    const failedRequest = httpMock.expectOne({
      method: 'PATCH',
      url: '/api/users/user-2/status',
    });
    const failedPayload = failedRequest.request.body as { isActive: boolean };
    failedRequest.flush(
      { detail: 'No puedes desactivar tu propia cuenta de acceso.' },
      { status: 409, statusText: 'Conflict' }
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const errorAlert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    const activeRowAfterError = fixture.nativeElement.querySelector(
      '[data-testid="user-row"]'
    ) as HTMLElement;
    const activeTextAfterError = activeRowAfterError.textContent as string;

    toggleButton.click();
    await fixture.whenStable();
    const deactivateRequest = httpMock.expectOne({
      method: 'PATCH',
      url: '/api/users/user-2/status',
    });
    const deactivatePayload = deactivateRequest.request.body as { isActive: boolean };
    deactivateRequest.flush({
      id: 'user-2',
      employeeId: 'employee-2',
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
      username: 'grace.op',
      isActive: false,
      lastLoginAt: null,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const inactiveRow = fixture.nativeElement.querySelector(
      '[data-testid="user-row"]'
    ) as HTMLElement;
    const activatedButton = fixture.nativeElement.querySelector(
      '[data-testid="toggle-user"]'
    ) as HTMLButtonElement;
    const inactiveText = inactiveRow.textContent as string;
    const inactiveButtonText = activatedButton.textContent as string;

    activatedButton.click();
    await fixture.whenStable();
    const activateRequest = httpMock.expectOne({
      method: 'PATCH',
      url: '/api/users/user-2/status',
    });
    const activatePayload = activateRequest.request.body as { isActive: boolean };
    activateRequest.flush({
      id: 'user-2',
      employeeId: 'employee-2',
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
      username: 'grace.op',
      isActive: true,
      lastLoginAt: null,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const activeRow = fixture.nativeElement.querySelector(
      '[data-testid="user-row"]'
    ) as HTMLElement;

    // Assert
    expect(failedPayload).toEqual({ isActive: false });
    expect(errorAlert.textContent).toContain('No puedes desactivar tu propia cuenta de acceso.');
    expect(activeTextAfterError).toContain('Activa');
    expect(deactivatePayload).toEqual({ isActive: false });
    expect(inactiveText).toContain('Inactiva');
    expect(inactiveButtonText).toContain('Activar');
    expect(activatePayload).toEqual({ isActive: true });
    expect(activeRow.textContent).toContain('Activa');
    httpMock.verify();
  });

  it('userDirectory_removesAccountAfterConfirmation_AndSkipsWhenCancelled', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-user"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const rowsAfterCancel = fixture.nativeElement.querySelectorAll('[data-testid="user-row"]');
    httpMock.expectNone({ method: 'DELETE', url: '/api/users/user-2' });

    confirmSpy.mockReturnValue(true);
    deleteButton.click();
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/users/user-2' })
      .flush(null, { status: 204, statusText: 'No Content' });
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged([]));
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar la cuenta de acceso de "Grace Hopper"?');
    expect(rowsAfterCancel.length).toBe(1);
    const rowsAfterRemoval = fixture.nativeElement.querySelectorAll('[data-testid="user-row"]');
    expect(rowsAfterRemoval.length).toBe(0);
    const content = fixture.nativeElement.textContent as string;
    expect(content).toContain('No hay cuentas de acceso registradas.');
    httpMock.verify();
    confirmSpy.mockRestore();
  });
  it('userDirectory_recoversFromUpdate404_ShowsDetail_AndReturnsToCreateMode', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-user"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#user-username', 'grace.missing');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'PUT', url: '/api/users/user-2' })
      .flush(
        { detail: 'La cuenta de acceso no existe.' },
        { status: 404, statusText: 'Not Found' }
      );
    await fixture.whenStable();
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged([]));
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('La cuenta de acceso no existe.');
    expect(fixture.nativeElement.querySelector('#user-employee')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Registrar cuenta de acceso');
    httpMock.verify();
  });

  it('userDirectory_recoversFromStatus404_AndReloadsDirectory', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-user"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    const toggleButton = fixture.nativeElement.querySelector(
      '[data-testid="toggle-user"]'
    ) as HTMLButtonElement;

    // Act
    toggleButton.click();
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'PATCH', url: '/api/users/user-2/status' })
      .flush(
        { detail: 'La cuenta de acceso ya no existe.' },
        { status: 404, statusText: 'Not Found' }
      );
    await fixture.whenStable();
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged([]));
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('La cuenta de acceso ya no existe.');
    expect(fixture.nativeElement.textContent).toContain('No hay cuentas de acceso registradas.');
    const formTitle = fixture.nativeElement.querySelector('.form-title') as HTMLElement;
    expect(document.activeElement).toBe(formTitle);
    expect(fixture.nativeElement.querySelector('#user-employee')).not.toBeNull();
    httpMock.verify();
  });

  it('userDirectory_mapsServerValidationErrors_ToSpanishFeedback', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged([]));
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const employeeSelect = fixture.nativeElement.querySelector(
      '#user-employee'
    ) as HTMLSelectElement;
    employeeSelect.value = 'employee-2';
    employeeSelect.dispatchEvent(new Event('change'));
    setInputValue(fixture.nativeElement, '#user-username', 'grace.op');
    setInputValue(fixture.nativeElement, '#user-password', 'Segura1!');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/users' }).flush(
      {
        detail: 'Revisa los campos del formulario.',
        errors: { Username: ['Ya existe una cuenta con ese nombre de usuario.'] },
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('Ya existe una cuenta con ese nombre de usuario.');
    httpMock.expectNone('/api/users');
    httpMock.verify();
  });

  it('userDirectory_showsSelfRemovalConflict_AndKeepsAccount', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'admin-1',
          employeeId: 'employee-1',
          employeeName: 'Ada Lovelace',
          role: 'Admin',
          username: 'ada.admin',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-user"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/users/admin-1' })
      .flush(
        { detail: 'No puedes eliminar tu propia cuenta de acceso.' },
        { status: 409, statusText: 'Conflict' }
      );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('No puedes eliminar tu propia cuenta de acceso.');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="user-row"]').length).toBe(1);
    httpMock.verify();
  });

  it('userDirectory_cancelEdit_ResetsForm_FocusesTitle_AndUpdatesPasswordRequirement', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-user"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    const editPassword = fixture.nativeElement.querySelector('#user-password') as HTMLInputElement;
    const employeeGroup = fixture.nativeElement.querySelector(
      '[role="group"][aria-labelledby="user-fixed-employee-label"]'
    ) as HTMLElement | null;
    const cancelButton = fixture.nativeElement.querySelector(
      'button.secondary'
    ) as HTMLButtonElement;
    expect(editPassword.hasAttribute('required')).toBe(false);
    expect(employeeGroup).not.toBeNull();

    // Act
    cancelButton.click();
    fixture.detectChanges();

    // Assert
    expect(fixture.nativeElement.querySelector('#user-employee')).not.toBeNull();
    const createPassword = fixture.nativeElement.querySelector(
      '#user-password'
    ) as HTMLInputElement;
    expect(createPassword.hasAttribute('required')).toBe(true);
    expect((fixture.nativeElement.querySelector('#user-username') as HTMLInputElement).value).toBe(
      ''
    );
    const formTitle = fixture.nativeElement.querySelector('.form-title') as HTMLElement;
    expect(document.activeElement).toBe(formTitle);
    httpMock.verify();
  });

  it('userDirectory_statusToggle_WhileEditing_KeepsFormStateInSync', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: null,
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-user"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    const checkbox = fixture.nativeElement.querySelector(
      'input[type="checkbox"]'
    ) as HTMLInputElement;
    const toggleButton = fixture.nativeElement.querySelector(
      '[data-testid="toggle-user"]'
    ) as HTMLButtonElement;

    // Act
    toggleButton.click();
    await fixture.whenStable();
    httpMock.expectOne({ method: 'PATCH', url: '/api/users/user-2/status' }).flush({
      id: 'user-2',
      employeeId: 'employee-2',
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
      username: 'grace.op',
      isActive: false,
      lastLoginAt: null,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(checkbox.checked).toBe(false);
    const row = fixture.nativeElement.querySelector('[data-testid="user-row"]') as HTMLElement;
    expect(row.textContent).toContain('Inactiva');
    const status = fixture.nativeElement.querySelector('[role="status"]') as HTMLElement | null;
    expect(status?.textContent).toContain('Cuenta desactivada.');
    httpMock.verify();
  });

  it('userDirectory_showsInvalidDateLabel_ForUnparseableLastLogin', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(
      paged([
        {
          id: 'user-2',
          employeeId: 'employee-2',
          employeeName: 'Grace Hopper',
          role: 'RideOperator',
          username: 'grace.op',
          isActive: true,
          lastLoginAt: 'not-a-date',
        },
      ])
    );
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const row = fixture.nativeElement.querySelector('[data-testid="user-row"]') as HTMLElement;
    expect(row.textContent).toContain('Fecha inválida');
    expect(row.textContent).not.toContain('Sin ingresos');
    httpMock.verify();
  });

  it('userDirectory_usersLoadError_DoesNotRenderEmptyDirectoryState', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    httpMock
      .expectOne('/api/users?page=1&pageSize=10')
      .flush('error', { status: 500, statusText: 'Server Error' });
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const content = fixture.nativeElement.textContent as string;
    expect(content).toContain('No se pudieron cargar las cuentas de acceso. Intenta nuevamente.');
    expect(content).not.toContain('No hay cuentas de acceso registradas.');
    const status = fixture.nativeElement.querySelector('[role="status"]') as HTMLElement;
    expect(status.textContent).toContain(
      'No se pudieron cargar las cuentas de acceso. Intenta nuevamente.'
    );
    httpMock.verify();
  });

  it('userDirectory_employeesLoadError_AnnouncesError_AndHidesEmployeeSelection', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged([]));
    httpMock
      .expectOne('/api/users/available-employees')
      .flush('error', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const status = fixture.nativeElement.querySelector('[role="status"]') as HTMLElement;
    expect(status.textContent).toContain(
      'No se pudieron cargar los empleados. Intenta nuevamente.'
    );
    expect(fixture.nativeElement.querySelector('#user-employee')).toBeNull();
    expect(fixture.nativeElement.querySelector('label[for="user-employee"]')).toBeNull();
    httpMock.verify();
  });
  it('userDirectory_invalidSubmit_ClickingButton_RevealsInlineErrors_AndSkipsRequest', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [UserDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(UserDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/users?page=1&pageSize=10').flush(paged([]));
    httpMock.expectOne('/api/users/available-employees').flush(EMPLOYEE_OPTIONS);
    await fixture.whenStable();
    fixture.detectChanges();
    const submitButton = fixture.nativeElement.querySelector(
      'button[type="submit"]'
    ) as HTMLButtonElement;
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    expect(submitButton.disabled).toBe(false);
    submitButton.click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const formText = form.textContent as string;
    expect(formText).toContain('Selecciona un empleado.');
    expect(formText).toContain('Ingresa el nombre de usuario.');
    httpMock.expectNone({ method: 'POST', url: '/api/users' });
    httpMock.verify();
  });
});

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
