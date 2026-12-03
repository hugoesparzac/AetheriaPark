import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { beforeEach, vi } from 'vitest';
import { AuthService } from '../../core/auth/auth.service';
import { RideCatalog } from './ride-catalog';

describe('RideCatalog', () => {
  beforeEach(() => localStorage.clear());

  it('rideCatalog_rideOperator_showsMisAtraccionesAndSpanishEmptyState', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Mis atracciones');
    expect(text).toContain('No tienes atracciones asignadas.');
    httpMock.verify();
  });

  it('rideCatalog_rideOperator_hidesCreateAndDeleteControls', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const authService = TestBed.inject(AuthService);
    authService.signIn({
      token: createValidToken(),
      employeeName: 'Grace Hopper',
      role: 'RideOperator',
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: 'Clásica',
        ticketPrice: 150,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('form')).toBeNull();
    expect(element.querySelectorAll('[data-testid="delete-ride"]').length).toBe(0);
    expect(element.querySelectorAll('[data-testid="edit-ride"]').length).toBe(1);
    expect(element.textContent).toContain('Montaña Rusa');
    httpMock.verify();
  });

  it('rideCatalog_loadsAndDisplaysRides_withPriceAndSpanishStatus', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    const request = httpMock.expectOne('/api/rides');
    request.flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: 'Clásica',
        ticketPrice: 150,
        isActive: true,
      },
      {
        id: 'ride-2',
        name: 'Carrusel',
        description: null,
        ticketPrice: 80.5,
        isActive: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(request.request.method).toBe('GET');
    const rows = fixture.nativeElement.querySelectorAll(
      '[data-testid="ride-row"]'
    ) as NodeListOf<HTMLElement>;
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Montaña Rusa');
    expect(rows[0].textContent).toContain('150.00');
    expect(rows[0].textContent).toContain('Activa');
    expect(rows[1].textContent).toContain('Carrusel');
    expect(rows[1].textContent).toContain('80.50');
    expect(rows[1].textContent).toContain('Inactiva');
    httpMock.verify();
  });

  it('rideCatalog_showsSpanishFieldErrors_andSkipsRequest_whenFormIsInvalid', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const emptySubmitText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#ride-name', 'a'.repeat(101));
    setInputValue(fixture.nativeElement, '#ride-description', 'd'.repeat(501));
    setInputValue(fixture.nativeElement, '#ride-price', '10');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const longSubmitText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#ride-name', '   ');
    setInputValue(fixture.nativeElement, '#ride-description', '');
    setInputValue(fixture.nativeElement, '#ride-price', '10');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const whitespaceSubmitText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#ride-name', 'Montaña Rusa');
    setInputValue(fixture.nativeElement, '#ride-price', '12.345');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const decimalsSubmitText = fixture.nativeElement.textContent as string;

    // Assert
    expect(emptySubmitText).toContain('Ingresa el nombre de la atracción.');
    expect(emptySubmitText).toContain('Ingresa un precio mayor que cero.');
    expect(longSubmitText).toContain('El nombre no debe superar 100 caracteres.');
    expect(longSubmitText).toContain('La descripción no debe superar 500 caracteres.');
    expect(whitespaceSubmitText).toContain('Ingresa el nombre de la atracción.');
    expect(decimalsSubmitText).toContain('El precio debe tener como máximo dos decimales.');
    httpMock.expectNone({ method: 'POST', url: '/api/rides' });
    httpMock.verify();
  });

  it('rideCatalog_showsSpanishValidationMessage_whenBackendRejectsWith400', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    setInputValue(fixture.nativeElement, '#ride-name', 'Montaña Rusa');
    setInputValue(fixture.nativeElement, '#ride-price', '150');

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/rides' }).flush(
      {
        title: 'Datos inválidos',
        errors: { TicketPrice: ['El precio debe tener como máximo dos decimales.'] },
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('El precio debe tener como máximo dos decimales.');
    httpMock.expectNone({ method: 'POST', url: '/api/rides' });
    httpMock.verify();
  });

  it('rideCatalog_showsSpanishLoadError_whenCatalogRequestFails', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    httpMock
      .expectOne('/api/rides')
      .flush({ title: 'Error' }, { status: 500, statusText: 'Internal Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain(
      'No se pudieron cargar las atracciones. Intenta nuevamente.'
    );
    httpMock.verify();
  });

  it('rideCatalog_skipsDelete_whenConfirmationIsCancelled', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: 'Clásica',
        ticketPrice: 150,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-ride"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar la atracción "Montaña Rusa"?');
    httpMock.expectNone({ method: 'DELETE', url: '/api/rides/ride-1' });
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="ride-row"]');
    expect(rows.length).toBe(1);
    httpMock.verify();
  });

  it('rideCatalog_deletesRide_afterConfirmation', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: 'Clásica',
        ticketPrice: 150,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-ride"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/rides/ride-1' })
      .flush(null, { status: 204, statusText: 'No Content' });
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar la atracción "Montaña Rusa"?');
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="ride-row"]');
    expect(rows.length).toBe(0);
    httpMock.verify();
  });

  it('rideCatalog_updatesRide_whenEditingExistingEntry', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: 'Clásica',
        ticketPrice: 150,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;

    // Act
    editButton.click();
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#ride-name', 'Montaña Rusa Extrema');
    setInputValue(fixture.nativeElement, '#ride-description', 'Renovada');
    setInputValue(fixture.nativeElement, '#ride-price', '199.99');
    const activeCheckbox = fixture.nativeElement.querySelector('#ride-active') as HTMLInputElement;
    activeCheckbox.click();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const updateRequest = httpMock.expectOne({ method: 'PUT', url: '/api/rides/ride-1' });
    const payload = updateRequest.request.body as {
      name: string;
      description: string | null;
      ticketPrice: number;
      isActive: boolean;
    };
    updateRequest.flush({
      id: 'ride-1',
      name: 'Montaña Rusa Extrema',
      description: 'Renovada',
      ticketPrice: 199.99,
      isActive: false,
    });
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa Extrema',
        description: 'Renovada',
        ticketPrice: 199.99,
        isActive: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(payload).toEqual({
      name: 'Montaña Rusa Extrema',
      description: 'Renovada',
      ticketPrice: 199.99,
      isActive: false,
    });
    const row = fixture.nativeElement.querySelector('[data-testid="ride-row"]') as HTMLElement;
    expect(row.textContent).toContain('Montaña Rusa Extrema');
    expect(row.textContent).toContain('199.99');
    expect(row.textContent).toContain('Inactiva');
    httpMock.verify();
  });

  it('rideCatalog_showsSpanishConflictMessage_whenNameIsTaken', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    setInputValue(fixture.nativeElement, '#ride-name', 'Montaña Rusa');
    setInputValue(fixture.nativeElement, '#ride-price', '150');

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'POST', url: '/api/rides' })
      .flush(
        { title: 'Nombre duplicado', detail: 'Ya existe una atracción con ese nombre.' },
        { status: 409, statusText: 'Conflict' }
      );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('Ya existe una atracción con ese nombre.');
    httpMock.expectNone('/api/rides');
    httpMock.verify();
  });

  it('rideCatalog_createsRide_andRefreshesCatalog_whenFormIsValid', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    setInputValue(fixture.nativeElement, '#ride-name', '  Montaña Rusa  ');
    setInputValue(fixture.nativeElement, '#ride-description', '  Clásica  ');
    setInputValue(fixture.nativeElement, '#ride-price', '150');

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const createRequest = httpMock.expectOne({ method: 'POST', url: '/api/rides' });
    const payload = createRequest.request.body as {
      name: string;
      description: string | null;
      ticketPrice: number;
      isActive: boolean;
    };
    createRequest.flush({
      id: 'ride-1',
      name: 'Montaña Rusa',
      description: 'Clásica',
      ticketPrice: 150,
      isActive: true,
    });
    httpMock.expectOne('/api/rides').flush([
      {
        id: 'ride-1',
        name: 'Montaña Rusa',
        description: 'Clásica',
        ticketPrice: 150,
        isActive: true,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(payload).toEqual({
      name: 'Montaña Rusa',
      description: 'Clásica',
      ticketPrice: 150,
      isActive: true,
    });
    const row = fixture.nativeElement.querySelector('[data-testid="ride-row"]') as HTMLElement;
    expect(row.textContent).toContain('Montaña Rusa');
    expect(row.textContent).toContain('150.00');
    expect(row.textContent).toContain('Activa');
    httpMock.verify();
  });
});

function createValidToken(): string {
  const exp = Math.floor(Date.now() / 1000) + 60;
  const payload = btoa(JSON.stringify({ exp }));
  return `header.${payload}.signature`;
}

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
