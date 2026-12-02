import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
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
    httpMock.expectOne('/api/employees').flush(EMPLOYEES);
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
    httpMock.expectOne('/api/users').flush([
      {
        id: 'user-1',
        employeeId: 'employee-1',
        employeeName: 'Ada Lovelace',
        role: 'Admin',
        username: 'ada.admin',
        isActive: true,
        lastLoginAt: null,
      },
    ]);
    httpMock.expectOne('/api/employees').flush(EMPLOYEES);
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
    httpMock.expectOne('/api/users').flush([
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
    ]);
    httpMock.expectOne('/api/employees').flush(EMPLOYEES);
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
    httpMock.expectOne('/api/users').flush([
      {
        id: 'user-2',
        employeeId: 'employee-2',
        employeeName: 'Grace Hopper',
        role: 'RideOperator',
        username: 'grace.op',
        isActive: true,
        lastLoginAt: null,
      },
    ]);
    httpMock.expectOne('/api/employees').flush(EMPLOYEES);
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
    httpMock.expectOne('/api/users').flush([
      {
        id: 'user-2',
        employeeId: 'employee-2',
        employeeName: 'Grace Hopper',
        role: 'RideOperator',
        username: 'grace.updated',
        isActive: true,
        lastLoginAt: null,
      },
    ]);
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
    httpMock.expectOne('/api/users').flush([
      {
        id: 'user-2',
        employeeId: 'employee-2',
        employeeName: 'Grace Hopper',
        role: 'RideOperator',
        username: 'grace.updated',
        isActive: true,
        lastLoginAt: null,
      },
    ]);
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
    httpMock.expectOne('/api/users').flush([
      {
        id: 'user-2',
        employeeId: 'employee-2',
        employeeName: 'Grace Hopper',
        role: 'RideOperator',
        username: 'grace.op',
        isActive: true,
        lastLoginAt: null,
      },
    ]);
    httpMock.expectOne('/api/employees').flush(EMPLOYEES);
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
    httpMock.expectOne('/api/users').flush([
      {
        id: 'user-2',
        employeeId: 'employee-2',
        employeeName: 'Grace Hopper',
        role: 'RideOperator',
        username: 'grace.op',
        isActive: true,
        lastLoginAt: null,
      },
    ]);
    httpMock.expectOne('/api/employees').flush(EMPLOYEES);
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
    httpMock.expectOne('/api/users').flush([]);
    httpMock.expectOne('/api/employees').flush(EMPLOYEES);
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
});

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
