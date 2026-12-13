import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { paged } from '../../shared/pagination/paged-result.spec-helper';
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged([]));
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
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

  it('rideCatalog_addsDailyAndWeekdaySchedules', async () => {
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    setInputValue(fixture.nativeElement, '#schedule-start', '10:00');
    setInputValue(fixture.nativeElement, '#schedule-end', '12:00');
    setInputValue(fixture.nativeElement, '#schedule-duration', '30');
    setInputValue(fixture.nativeElement, '#schedule-capacity', '20');
    const scheduleForm = fixture.nativeElement.querySelector(
      '[data-testid="schedule-form"]'
    ) as HTMLFormElement;
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const dailyRequest = httpMock.expectOne('/api/rides/ride-1/schedules');
    const dailyBody = dailyRequest.request.body as Record<string, unknown>;
    dailyRequest.flush({
      id: 'schedule-1',
      rideId: 'ride-1',
      dayOfWeek: null,
      startTime: '10:00:00',
      endTime: '12:00:00',
      slotDurationMinutes: 30,
      slotCapacity: 20,
    });
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([
      {
        id: 'schedule-1',
        rideId: 'ride-1',
        dayOfWeek: null,
        startTime: '10:00:00',
        endTime: '12:00:00',
        slotDurationMinutes: 30,
        slotCapacity: 20,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    setSelectValue(fixture.nativeElement, '#schedule-day', '3');
    setInputValue(fixture.nativeElement, '#schedule-start', '14:00');
    setInputValue(fixture.nativeElement, '#schedule-end', '16:00');
    setInputValue(fixture.nativeElement, '#schedule-duration', '60');
    setInputValue(fixture.nativeElement, '#schedule-capacity', '40');
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const weekdayRequest = httpMock.expectOne('/api/rides/ride-1/schedules');
    const weekdayBody = weekdayRequest.request.body as Record<string, unknown>;
    weekdayRequest.flush({
      id: 'schedule-2',
      rideId: 'ride-1',
      dayOfWeek: 3,
      startTime: '14:00:00',
      endTime: '16:00:00',
      slotDurationMinutes: 60,
      slotCapacity: 40,
    });
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([
      {
        id: 'schedule-1',
        rideId: 'ride-1',
        dayOfWeek: null,
        startTime: '10:00:00',
        endTime: '12:00:00',
        slotDurationMinutes: 30,
        slotCapacity: 20,
      },
      {
        id: 'schedule-2',
        rideId: 'ride-1',
        dayOfWeek: 3,
        startTime: '14:00:00',
        endTime: '16:00:00',
        slotDurationMinutes: 60,
        slotCapacity: 40,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(dailyRequest.request.method).toBe('POST');
    expect(dailyBody['dayOfWeek']).toBeNull();
    expect(dailyBody['startTime']).toBe('10:00:00');
    expect(dailyBody['endTime']).toBe('12:00:00');
    expect(dailyBody['slotDurationMinutes']).toBe(30);
    expect(dailyBody['slotCapacity']).toBe(20);
    expect(weekdayRequest.request.method).toBe('POST');
    expect(weekdayBody['dayOfWeek']).toBe(3);
    expect(weekdayBody['startTime']).toBe('14:00:00');
    expect(weekdayBody['endTime']).toBe('16:00:00');
    expect(weekdayBody['slotDurationMinutes']).toBe(60);
    expect(weekdayBody['slotCapacity']).toBe(40);
    const rows = fixture.nativeElement.querySelectorAll(
      '[data-testid="schedule-row"]'
    ) as NodeListOf<HTMLElement>;
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Todos los días');
    expect(rows[1].textContent).toContain('Miércoles');
    httpMock.verify();
  });

  it('rideCatalog_invalidSchedule_showsSpanishErrorsWithoutRequest', async () => {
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const scheduleForm = fixture.nativeElement.querySelector(
      '[data-testid="schedule-form"]'
    ) as HTMLFormElement;

    // Act
    setInputValue(fixture.nativeElement, '#schedule-start', '11:00');
    setInputValue(fixture.nativeElement, '#schedule-end', '10:00');
    setInputValue(fixture.nativeElement, '#schedule-duration', '30');
    setInputValue(fixture.nativeElement, '#schedule-capacity', '20');
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const closingErrorText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#schedule-start', '10:00');
    setInputValue(fixture.nativeElement, '#schedule-end', '11:15');
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const alignmentErrorText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#schedule-start', '');
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const requiredErrorText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#schedule-start', '10:00');
    setInputValue(fixture.nativeElement, '#schedule-end', '12:00');
    setInputValue(fixture.nativeElement, '#schedule-duration', '2.5');
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const integerErrorText = fixture.nativeElement.textContent as string;

    // Assert
    expect(closingErrorText).toContain(
      'La hora de cierre debe ser posterior a la hora de apertura.'
    );
    expect(alignmentErrorText).toContain(
      'La duración de la ventana debe ser al menos una franja y múltiplo exacto de la duración de la franja.'
    );
    expect(requiredErrorText).toContain('Ingresa la hora de apertura.');
    expect(integerErrorText).toContain('La duración debe ser un número entero.');
    httpMock.expectNone('/api/rides/ride-1/schedules');
    httpMock.verify();
  });

  it('rideCatalog_editsSchedule_andRefreshesRow', async () => {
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editRideButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;
    editRideButton.click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([
      {
        id: 'schedule-1',
        rideId: 'ride-1',
        dayOfWeek: 1,
        startTime: '10:00:00',
        endTime: '12:00:00',
        slotDurationMinutes: 30,
        slotCapacity: 20,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    const editScheduleButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-schedule"]'
    ) as HTMLButtonElement;
    editScheduleButton.click();
    fixture.detectChanges();
    const populatedStart = (
      fixture.nativeElement.querySelector('#schedule-start') as HTMLInputElement
    ).value;
    setInputValue(fixture.nativeElement, '#schedule-start', '15:00');
    setInputValue(fixture.nativeElement, '#schedule-end', '17:00');
    setInputValue(fixture.nativeElement, '#schedule-duration', '60');
    setInputValue(fixture.nativeElement, '#schedule-capacity', '40');
    const scheduleForm = fixture.nativeElement.querySelector(
      '[data-testid="schedule-form"]'
    ) as HTMLFormElement;
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const updateRequest = httpMock.expectOne('/api/rides/ride-1/schedules/schedule-1');
    const updateBody = updateRequest.request.body as Record<string, unknown>;
    updateRequest.flush({
      id: 'schedule-1',
      rideId: 'ride-1',
      dayOfWeek: 1,
      startTime: '15:00:00',
      endTime: '17:00:00',
      slotDurationMinutes: 60,
      slotCapacity: 40,
    });
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([
      {
        id: 'schedule-1',
        rideId: 'ride-1',
        dayOfWeek: 1,
        startTime: '15:00:00',
        endTime: '17:00:00',
        slotDurationMinutes: 60,
        slotCapacity: 40,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(populatedStart).toBe('10:00');
    expect(updateRequest.request.method).toBe('PUT');
    expect(updateBody['startTime']).toBe('15:00:00');
    expect(updateBody['slotCapacity']).toBe(40);
    const row = fixture.nativeElement.querySelector('[data-testid="schedule-row"]') as HTMLElement;
    expect(row.textContent).toContain('15:00–17:00');
    expect(row.textContent).toContain('60 min');
    expect(row.textContent).toContain('40');
    httpMock.verify();
  });

  it('rideCatalog_removesSchedule_afterConfirmation', async () => {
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editRideButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;
    editRideButton.click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([
      {
        id: 'schedule-1',
        rideId: 'ride-1',
        dayOfWeek: 1,
        startTime: '10:00:00',
        endTime: '12:00:00',
        slotDurationMinutes: 30,
        slotCapacity: 20,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true);

    // Act
    const removeButton = fixture.nativeElement.querySelector(
      '[data-testid="remove-schedule"]'
    ) as HTMLButtonElement;
    removeButton.click();
    await fixture.whenStable();
    const deleteRequest = httpMock.expectOne('/api/rides/ride-1/schedules/schedule-1');
    deleteRequest.flush(null);
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar el horario de Lunes?');
    expect(deleteRequest.request.method).toBe('DELETE');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="schedule-row"]').length).toBe(0);
    expect(fixture.nativeElement.textContent).toContain('Sin horarios configurados.');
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
    const request = httpMock.expectOne('/api/rides?page=1&pageSize=10');
    request.flush(
      paged([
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
      ])
    );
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

  it('rideCatalog_resetsPageAndAnnouncesCreate', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const rides = Array.from({ length: 10 }, (_, index) => ({
      id: `ride-${index}`,
      name: `Ride${index}`,
      description: null,
      ticketPrice: 100,
      isActive: true,
    }));
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged(rides, 1, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();
    const next = Array.from(fixture.nativeElement.querySelectorAll('.pagination button')).find(
      (button) => (button as HTMLElement).textContent?.includes('Siguiente')
    ) as HTMLButtonElement;
    next.click();
    await fixture.whenStable();
    httpMock.expectOne('/api/rides?page=2&pageSize=10').flush(paged(rides, 2, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#ride-name', 'Nueva Atracción');
    setInputValue(fixture.nativeElement, '#ride-price', '100');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/rides' }).flush({
      id: 'ride-new',
      name: 'Nueva Atracción',
      description: null,
      ticketPrice: 100,
      isActive: true,
    });
    await fixture.whenStable();
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged(rides, 1, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Atracción registrada.');
    expect(text).toContain('Página 1 de 3');
    httpMock.verify();
  });

  it('rideCatalog_paginatesCatalogAndChangesPageSize', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const rides = Array.from({ length: 10 }, (_, index) => ({
      id: `ride-${index}`,
      name: `Ride${index}`,
      description: null,
      ticketPrice: 100,
      isActive: true,
    }));
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged(rides, 1, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();
    const next = Array.from(fixture.nativeElement.querySelectorAll('.pagination button')).find(
      (button) => (button as HTMLElement).textContent?.includes('Siguiente')
    ) as HTMLButtonElement;

    // Act
    next.click();
    await fixture.whenStable();
    httpMock.expectOne('/api/rides?page=2&pageSize=10').flush(paged(rides, 2, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();
    const pageTwoText = fixture.nativeElement.textContent as string;
    const select = fixture.nativeElement.querySelector('.pagination select') as HTMLSelectElement;
    select.value = '30';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    httpMock.expectOne('/api/rides?page=1&pageSize=30').flush(paged(rides, 1, 30, 25));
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

  it('rideCatalog_showsSpanishFieldErrors_andSkipsRequest_whenFormIsInvalid', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [RideCatalog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RideCatalog);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged([]));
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged([]));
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
      .expectOne('/api/rides?page=1&pageSize=10')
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

  it('rideCatalog_rideOperator_seesCatalogLoadError', async () => {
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
    httpMock
      .expectOne('/api/rides?page=1&pageSize=10')
      .flush({ title: 'Error' }, { status: 500, statusText: 'Internal Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert).not.toBeNull();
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar la atracción "Montaña Rusa"?');
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="ride-row"]');
    expect(rows.length).toBe(0);
    httpMock.verify();
  });

  it('rideCatalog_rideOperator_updatesAssignedRide', async () => {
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([]);
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#ride-name', 'Montaña Rusa Extrema');
    setInputValue(fixture.nativeElement, '#ride-price', '199.99');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const updateRequest = httpMock.expectOne({ method: 'PUT', url: '/api/rides/ride-1' });
    const payload = updateRequest.request.body as {
      name: string;
      ticketPrice: number;
    };
    updateRequest.flush({
      id: 'ride-1',
      name: 'Montaña Rusa Extrema',
      description: 'Clásica',
      ticketPrice: 199.99,
      isActive: true,
    });
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa Extrema',
          description: 'Clásica',
          ticketPrice: 199.99,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(payload.name).toBe('Montaña Rusa Extrema');
    expect(payload.ticketPrice).toBe(199.99);
    const row = fixture.nativeElement.querySelector('[data-testid="ride-row"]') as HTMLElement;
    expect(row.textContent).toContain('Montaña Rusa Extrema');
    httpMock.verify();
  });

  it('rideCatalog_showsSpanishOverlapMessage_whenScheduleConflicts', async () => {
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editRideButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;
    editRideButton.click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([
      {
        id: 'schedule-1',
        rideId: 'ride-1',
        dayOfWeek: 1,
        startTime: '10:00:00',
        endTime: '12:00:00',
        slotDurationMinutes: 30,
        slotCapacity: 20,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    setInputValue(fixture.nativeElement, '#schedule-start', '11:00');
    setInputValue(fixture.nativeElement, '#schedule-end', '13:00');
    setInputValue(fixture.nativeElement, '#schedule-duration', '30');
    setInputValue(fixture.nativeElement, '#schedule-capacity', '20');
    const scheduleForm = fixture.nativeElement.querySelector(
      '[data-testid="schedule-form"]'
    ) as HTMLFormElement;
    scheduleForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/rides/ride-1/schedules' }).flush(
      {
        title: 'Horario superpuesto',
        detail: 'La franja se superpone con otro horario activo de la atracción.',
      },
      { status: 409, statusText: 'Conflict' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain(
      'La franja se superpone con otro horario activo de la atracción.'
    );
    httpMock.verify();
  });

  it('rideCatalog_clearsSchedules_whenSwitchingRides', async () => {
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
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
          ticketPrice: 80,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editButtons = fixture.nativeElement.querySelectorAll(
      '[data-testid="edit-ride"]'
    ) as NodeListOf<HTMLButtonElement>;
    editButtons[0].click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([
      {
        id: 'schedule-1',
        rideId: 'ride-1',
        dayOfWeek: 1,
        startTime: '10:00:00',
        endTime: '12:00:00',
        slotDurationMinutes: 30,
        slotCapacity: 20,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    editButtons[1].click();
    fixture.detectChanges();

    // Assert
    expect(fixture.nativeElement.querySelectorAll('[data-testid="schedule-row"]').length).toBe(0);
    httpMock.expectOne('/api/rides/ride-2/schedules').flush([]);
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-ride"]'
    ) as HTMLButtonElement;

    // Act
    editButton.click();
    fixture.detectChanges();
    httpMock.expectOne('/api/rides/ride-1/schedules').flush([]);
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa Extrema',
          description: 'Renovada',
          ticketPrice: 199.99,
          isActive: false,
        },
      ])
    );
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged([]));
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(paged([]));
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
    httpMock.expectOne('/api/rides?page=1&pageSize=10').flush(
      paged([
        {
          id: 'ride-1',
          name: 'Montaña Rusa',
          description: 'Clásica',
          ticketPrice: 150,
          isActive: true,
        },
      ])
    );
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

function setSelectValue(root: HTMLElement, selector: string, value: string): void {
  const select = root.querySelector(selector) as HTMLSelectElement;
  select.value = value;
  select.dispatchEvent(new Event('change'));
}
