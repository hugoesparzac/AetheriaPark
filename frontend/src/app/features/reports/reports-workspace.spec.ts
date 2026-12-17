import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LOCALE_ID } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ReportsWorkspace } from './reports-workspace';

describe('ReportsWorkspace', () => {
  it('reportsWorkspace_filtersByRideWithStatusLabelsAndShowsRideNameDateAndCount', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [
        { id: 'ride-1', name: 'Carrusel', status: 'Active' },
        { id: 'ride-2', name: 'Rueda', status: 'Inactive' },
        { id: 'ride-3', name: 'Splash', status: 'Removed' },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({
        date: '2026-12-14',
        rideId: null,
        rideName: null,
        count: 4,
      });
    flushAutoReports(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#reports-ride') as HTMLSelectElement;

    // Act
    rideSelect.value = 'ride-3';
    rideSelect.dispatchEvent(new Event('change'));
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const reportRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-tickets'
    );
    const params = reportRequest.request.params;
    reportRequest.flush({
      date: '2026-12-14',
      rideId: 'ride-3',
      rideName: 'Splash',
      count: 2,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: switch back to all rides
    rideSelect.value = '';
    rideSelect.dispatchEvent(new Event('change'));
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const allRidesRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-tickets'
    );
    allRidesRequest.flush({
      date: '2026-12-14',
      rideId: null,
      rideName: null,
      count: 4,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const optionLabels = Array.from(rideSelect.options).map((option) => option.textContent?.trim());
    expect(optionLabels).toEqual([
      'Todas las atracciones',
      'Carrusel',
      'Rueda (Desactivada)',
      'Splash (Eliminada)',
    ]);
    expect(params.get('date')).toBe('2026-12-14');
    expect(params.get('rideId')).toBe('ride-3');
    expect(allRidesRequest.request.params.has('rideId')).toBe(false);
    const result = root.querySelector('[data-testid="daily-tickets-result"]') as HTMLElement;
    expect(result.textContent).toContain('Boletos vendidos en todas las atracciones');
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '4'
    );
    expect(root.textContent).toContain('14/12/2026');
    httpMock.verify();
  });

  it('reportsWorkspace_showsValidationAndBackendErrorsInSpanish', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [{ id: 'ride-9', name: 'Splash', status: 'Removed' }],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({
        date: '2026-12-14',
        rideId: null,
        rideName: null,
        count: 0,
      });
    flushAutoReports(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = root.querySelector('form') as HTMLFormElement;

    // Act: missing date
    setInputValue(root, '#reports-date', '');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('.field-error')?.textContent).toContain('La fecha es obligatoria.');
    httpMock.expectNone((request) => request.url === '/api/reports/daily-tickets');

    // Act: a ride removed after the context load is rejected by the API
    const rideSelect = root.querySelector('#reports-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-9';
    rideSelect.dispatchEvent(new Event('change'));
    setInputValue(root, '#reports-date', '2026-12-10');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('[data-testid="daily-tickets-loading"]')?.textContent).toContain(
      'Consultando boletos vendidos…'
    );
    const notFoundRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-tickets'
    );
    expect(notFoundRequest.request.params.get('date')).toBe('2026-12-10');
    expect(notFoundRequest.request.params.get('rideId')).toBe('ride-9');
    notFoundRequest.flush(
      {
        title: 'Atracción no encontrada',
        detail: 'La atracción no existe.',
        status: 404,
      },
      { status: 404, statusText: 'Not Found' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('.form-error')?.textContent).toContain('La atracción no existe.');

    // Act: backend validation problem
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const badRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-tickets'
    );
    badRequest.flush(
      {
        title: 'Datos inválidos',
        detail: 'Revisa los campos del formulario.',
        status: 400,
        errors: { date: ['La fecha no es válida. Usa el formato AAAA-MM-DD.'] },
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('.form-error')?.textContent).toContain(
      'La fecha no es válida. Usa el formato AAAA-MM-DD.'
    );
    httpMock.verify();
  });

  it('reportsWorkspace_loadsContextDefaultsToParkDateAndShowsZeroCount', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;

    // Act
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [
        { id: 'ride-1', name: 'Carrusel', status: 'Active' },
        { id: 'ride-2', name: 'Splash', status: 'Removed' },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const reportRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-tickets'
    );
    reportRequest.flush({
      date: '2026-12-14',
      rideId: null,
      rideName: null,
      count: 0,
    });
    flushAutoReports(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect((root.querySelector('#reports-date') as HTMLInputElement).value).toBe('2026-12-14');
    expect((root.querySelector('#reports-ride') as HTMLSelectElement).value).toBe('');
    const params = reportRequest.request.params;
    expect(params.get('date')).toBe('2026-12-14');
    expect(params.has('rideId')).toBe(false);
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '0'
    );
    expect(root.textContent).toContain('14/12/2026');
    httpMock.verify();
  });

  it('reportsWorkspace_retriesContextLoadAfterFailure', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush(
      {
        title: 'Error interno',
        detail: 'No fue posible cargar los filtros.',
        status: 500,
      },
      { status: 500, statusText: 'Internal Server Error' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: error shown, form absent
    expect(root.querySelector('.form-error')?.textContent).toContain(
      'No fue posible cargar los filtros.'
    );
    expect(root.querySelector('#reports-date')).toBeNull();

    // Act: retry
    (root.querySelector('#reports-retry') as HTMLButtonElement).click();
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({
        date: '2026-12-14',
        rideId: null,
        rideName: null,
        count: 0,
      });
    flushAutoReports(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect((root.querySelector('#reports-date') as HTMLInputElement).value).toBe('2026-12-14');
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '0'
    );
    httpMock.verify();
  });

  it('reportsWorkspace_defaultsDailyRevenueToParkDateAndMonthlyToParkMonthYearAndShowsZero', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;

    // Act
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-14', rideId: null, rideName: null, count: 0 });
    const dailyRevenueRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-revenue'
    );
    dailyRevenueRequest.flush({ date: '2026-12-14', netAmount: 0, saleCount: 0 });
    const monthlyRevenueRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/monthly-revenue'
    );
    monthlyRevenueRequest.flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect((root.querySelector('#daily-revenue-date') as HTMLInputElement).value).toBe(
      '2026-12-14'
    );
    expect((root.querySelector('#monthly-revenue-month') as HTMLSelectElement).value).toBe('12');
    expect((root.querySelector('#monthly-revenue-year') as HTMLInputElement).value).toBe('2026');
    expect(dailyRevenueRequest.request.params.get('date')).toBe('2026-12-14');
    expect(monthlyRevenueRequest.request.params.get('month')).toBe('12');
    expect(monthlyRevenueRequest.request.params.get('year')).toBe('2026');
    expect(
      (root.querySelector('[data-testid="daily-revenue-result"]') as HTMLElement).textContent
    ).toContain('14/12/2026');
    expect(root.querySelector('[data-testid="daily-revenue-amount"]')?.textContent?.trim()).toBe(
      '$0.00'
    );
    expect(root.querySelector('[data-testid="daily-revenue-count"]')?.textContent?.trim()).toBe(
      '0'
    );
    expect(root.querySelector('[data-testid="monthly-revenue-amount"]')?.textContent?.trim()).toBe(
      '$0.00'
    );
    expect(root.querySelector('[data-testid="monthly-revenue-count"]')?.textContent?.trim()).toBe(
      '0'
    );
    expect(root.textContent).toContain('Diciembre de 2026');
    const monthOptions = Array.from(
      (root.querySelector('#monthly-revenue-month') as HTMLSelectElement).options
    ).map((option) => option.textContent?.trim());
    expect(monthOptions).toEqual([
      'Enero',
      'Febrero',
      'Marzo',
      'Abril',
      'Mayo',
      'Junio',
      'Julio',
      'Agosto',
      'Septiembre',
      'Octubre',
      'Noviembre',
      'Diciembre',
    ]);
    flushTopBuyer(httpMock);
    flushTopSellingRide(httpMock);
    httpMock.verify();
  });

  it('reportsWorkspace_showsDailyAndMonthlyRevenueWithCurrencyAndSaleCount', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-14', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-14', netAmount: 101.5, saleCount: 4 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 1234.5, saleCount: 9 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('[data-testid="daily-revenue-amount"]')?.textContent?.trim()).toBe(
      '$101.50'
    );
    expect(root.querySelector('[data-testid="daily-revenue-count"]')?.textContent?.trim()).toBe(
      '4'
    );
    expect(root.querySelector('[data-testid="monthly-revenue-amount"]')?.textContent?.trim()).toBe(
      '$1,234.50'
    );
    expect(root.querySelector('[data-testid="monthly-revenue-count"]')?.textContent?.trim()).toBe(
      '9'
    );
    expect(root.textContent).toContain('14/12/2026');
    expect(root.textContent).toContain('Diciembre de 2026');

    // Act: query a different day
    setInputValue(root, '#daily-revenue-date', '2026-12-10');
    (root.querySelector('#daily-revenue-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    const nextDayRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-revenue'
    );
    nextDayRequest.flush({ date: '2026-12-10', netAmount: 45.5, saleCount: 2 });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(nextDayRequest.request.params.get('date')).toBe('2026-12-10');
    expect(root.querySelector('[data-testid="daily-revenue-amount"]')?.textContent?.trim()).toBe(
      '$45.50'
    );
    expect(root.querySelector('[data-testid="daily-revenue-count"]')?.textContent?.trim()).toBe(
      '2'
    );
    expect(root.textContent).toContain('10/12/2026');

    // Act: query a different month and year
    const monthSelect = root.querySelector('#monthly-revenue-month') as HTMLSelectElement;
    monthSelect.value = '01';
    monthSelect.dispatchEvent(new Event('change'));
    setInputValue(root, '#monthly-revenue-year', '2025');
    (root.querySelector('#monthly-revenue-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    const nextMonthRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/monthly-revenue'
    );
    nextMonthRequest.flush({ month: 1, year: 2025, netAmount: 3.25, saleCount: 1 });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(nextMonthRequest.request.params.get('month')).toBe('01');
    expect(nextMonthRequest.request.params.get('year')).toBe('2025');
    expect(root.querySelector('[data-testid="monthly-revenue-amount"]')?.textContent?.trim()).toBe(
      '$3.25'
    );
    expect(root.querySelector('[data-testid="monthly-revenue-count"]')?.textContent?.trim()).toBe(
      '1'
    );
    expect(root.textContent).toContain('Enero de 2025');
    flushTopBuyer(httpMock);
    flushTopSellingRide(httpMock);
    httpMock.verify();
  });

  it('reportsWorkspace_validatesMonthlyYearRangeAndShowsRevenueBackendErrorsInSpanish', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-14', rideId: null, rideName: null, count: 0 });
    flushAutoReports(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();
    const monthlyPanel = root.querySelector(
      '[aria-labelledby="monthly-revenue-title"]'
    ) as HTMLElement;

    // Act: out-of-range year is rejected in the client
    setInputValue(root, '#monthly-revenue-year', '1999');
    (root.querySelector('#monthly-revenue-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(monthlyPanel.querySelector('.field-error')?.textContent).toContain(
      'El año debe estar entre 2000 y 2100.'
    );
    httpMock.expectNone((request) => request.url === '/api/reports/monthly-revenue');

    // Act: a missing year is rejected in the client
    setInputValue(root, '#monthly-revenue-year', '');
    (root.querySelector('#monthly-revenue-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(monthlyPanel.querySelector('.field-error')?.textContent).toContain(
      'El año es obligatorio.'
    );
    httpMock.expectNone((request) => request.url === '/api/reports/monthly-revenue');

    // Act: a non-integer year is rejected in the client
    setInputValue(root, '#monthly-revenue-year', '2026.5');
    (root.querySelector('#monthly-revenue-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(monthlyPanel.querySelector('.field-error')?.textContent).toContain(
      'El año debe ser un número de 4 dígitos.'
    );
    httpMock.expectNone((request) => request.url === '/api/reports/monthly-revenue');

    // Act: a backend validation problem is surfaced in Spanish; a double click
    // while the request is in flight must not duplicate it
    setInputValue(root, '#monthly-revenue-year', '2026');
    const submitButton = root.querySelector('#monthly-revenue-submit') as HTMLButtonElement;
    submitButton.click();
    submitButton.click();
    await fixture.whenStable();
    const badRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/monthly-revenue'
    );
    badRequest.flush(
      {
        title: 'Datos inválidos',
        detail: 'Revisa los campos del formulario.',
        status: 400,
        errors: { month: ['El mes no es válido. Debe estar entre 1 y 12.'] },
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(monthlyPanel.querySelector('.form-error')?.textContent).toContain(
      'El mes no es válido. Debe estar entre 1 y 12.'
    );
    httpMock.verify();
  });

  it('reportsWorkspace_defaultsMonthlyRevenueToParkMonthWithSingleDigitMonth', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;

    // Act
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-03-05',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-03-05', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-03-05', netAmount: 0, saleCount: 0 });
    const monthlyRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/monthly-revenue'
    );
    monthlyRequest.flush({ month: 3, year: 2026, netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect((root.querySelector('#daily-revenue-date') as HTMLInputElement).value).toBe(
      '2026-03-05'
    );
    expect((root.querySelector('#monthly-revenue-month') as HTMLSelectElement).value).toBe('03');
    expect((root.querySelector('#monthly-revenue-year') as HTMLInputElement).value).toBe('2026');
    expect(monthlyRequest.request.params.get('month')).toBe('03');
    expect(monthlyRequest.request.params.get('year')).toBe('2026');
    expect(root.textContent).toContain('Marzo de 2026');
    flushTopBuyer(httpMock);
    flushTopSellingRide(httpMock);
    httpMock.verify();
  });

  it('reportsWorkspace_isolatesRevenuePanelErrorFromOtherResults', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: only the daily revenue request fails
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-14', rideId: null, rideName: null, count: 5 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush(
        { title: 'Error interno', detail: 'No fue posible calcular los ingresos.', status: 500 },
        { status: 500, statusText: 'Internal Server Error' }
      );
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 88.5, saleCount: 3 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: other panels keep their results
    const dailyRevenuePanel = root.querySelector(
      '[aria-labelledby="daily-revenue-title"]'
    ) as HTMLElement;
    expect(dailyRevenuePanel.querySelector('.form-error')?.textContent).toContain(
      'No fue posible calcular los ingresos.'
    );
    expect(root.querySelector('[data-testid="daily-revenue-result"]')).toBeNull();
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '5'
    );
    expect(root.querySelector('[data-testid="monthly-revenue-amount"]')?.textContent?.trim()).toBe(
      '$88.50'
    );

    // Act: retry only the daily revenue panel with a double click
    const submitButton = root.querySelector('#daily-revenue-submit') as HTMLButtonElement;
    submitButton.click();
    submitButton.click();
    await fixture.whenStable();
    const retryRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/daily-revenue'
    );
    retryRequest.flush({ date: '2026-12-14', netAmount: 12.25, saleCount: 1 });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(dailyRevenuePanel.querySelector('.form-error')).toBeNull();
    expect(root.querySelector('[data-testid="daily-revenue-amount"]')?.textContent?.trim()).toBe(
      '$12.25'
    );
    flushTopBuyer(httpMock);
    flushTopSellingRide(httpMock);
    httpMock.verify();
  });
  it('reportsWorkspace_autoLoadsOperatorAssignmentsWithSummaryCountsAndSpanishStatusLabels', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });

    // Act
    const operatorRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/operator-assignments'
    );
    operatorRequest.flush({
      totalOperators: 2,
      unassignedOperators: 1,
      operators: [
        {
          employeeId: 'employee-1',
          fullName: 'Grace Hopper',
          documentNumber: 'EMP-001',
          email: 'grace.hopper@aetheria.park',
          assignedRideCount: 2,
          rides: [
            { rideId: 'ride-1', name: 'Carrusel', status: 'Active' },
            { rideId: 'ride-2', name: 'Rueda', status: 'Inactive' },
          ],
        },
        {
          employeeId: 'employee-2',
          fullName: 'Alan Turing',
          documentNumber: 'EMP-002',
          email: 'alan.turing@aetheria.park',
          assignedRideCount: 0,
          rides: [],
        },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(operatorRequest.request.method).toBe('GET');
    const panel = root.querySelector(
      '[aria-labelledby="operator-assignments-title"]'
    ) as HTMLElement;
    expect(panel).not.toBeNull();
    expect(panel.textContent).toContain('Operadores activos y atracciones asignadas');
    expect(
      root.querySelector('[data-testid="operator-assignments-total"]')?.textContent?.trim()
    ).toBe('2');
    expect(
      root.querySelector('[data-testid="operator-assignments-unassigned"]')?.textContent?.trim()
    ).toBe('1');
    const operatorRows = Array.from(root.querySelectorAll('[data-testid="operator-row"]'));
    expect(operatorRows.length).toBe(2);
    expect(operatorRows[0].textContent).toContain('Grace Hopper');
    expect(operatorRows[0].textContent).toContain('EMP-001');
    expect(operatorRows[0].textContent).toContain('grace.hopper@aetheria.park');
    expect(operatorRows[0].textContent).toContain('Atracciones asignadas: 2');
    const rideChips = Array.from(
      operatorRows[0].querySelectorAll('[data-testid="operator-ride"]')
    ).map((chip) => chip.textContent?.replace(/\s+/g, ' ').trim());
    expect(rideChips).toEqual(['Carrusel Activa', 'Rueda Desactivada']);
    expect(operatorRows[1].textContent).toContain('Alan Turing');
    expect(operatorRows[1].textContent).toContain('Sin atracciones asignadas');
    flushTopBuyer(httpMock);
    flushTopSellingRide(httpMock);
    httpMock.verify();
  });

  it('reportsWorkspace_refreshesOperatorAssignmentsManually', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({
        totalOperators: 1,
        unassignedOperators: 0,
        operators: [
          {
            employeeId: 'employee-1',
            fullName: 'Grace Hopper',
            documentNumber: 'EMP-001',
            email: 'grace.hopper@aetheria.park',
            assignedRideCount: 1,
            rides: [{ rideId: 'ride-1', name: 'Carrusel', status: 'Active' }],
          },
        ],
      });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(
      root.querySelector('[data-testid="operator-assignments-total"]')?.textContent?.trim()
    ).toBe('1');

    // Act
    const refreshButton = root.querySelector('#operator-assignments-refresh') as HTMLButtonElement;
    refreshButton.click();
    refreshButton.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(refreshButton.disabled).toBe(true);
    expect(root.querySelector('[data-testid="operator-assignments-loading"]')).not.toBeNull();
    const refreshRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/operator-assignments'
    );
    refreshRequest.flush({
      totalOperators: 2,
      unassignedOperators: 1,
      operators: [
        {
          employeeId: 'employee-1',
          fullName: 'Grace Hopper',
          documentNumber: 'EMP-001',
          email: 'grace.hopper@aetheria.park',
          assignedRideCount: 0,
          rides: [],
        },
        {
          employeeId: 'employee-3',
          fullName: 'Katherine Johnson',
          documentNumber: 'EMP-003',
          email: 'katherine.johnson@aetheria.park',
          assignedRideCount: 1,
          rides: [{ rideId: 'ride-2', name: 'Rueda', status: 'Inactive' }],
        },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(refreshButton.disabled).toBe(false);
    expect(root.querySelector('[data-testid="operator-assignments-loading"]')).toBeNull();
    expect(
      root.querySelector('[data-testid="operator-assignments-total"]')?.textContent?.trim()
    ).toBe('2');
    expect(
      root.querySelector('[data-testid="operator-assignments-unassigned"]')?.textContent?.trim()
    ).toBe('1');
    const operatorRows = Array.from(root.querySelectorAll('[data-testid="operator-row"]'));
    expect(
      operatorRows.map((row) => row.querySelector('.operator-name')?.textContent?.trim())
    ).toEqual(['Grace Hopper', 'Katherine Johnson']);
    expect(operatorRows[0].querySelector('[data-testid="operator-unassigned"]')).not.toBeNull();
    expect(operatorRows[1].textContent).toContain('Desactivada');
    flushTopBuyer(httpMock);
    flushTopSellingRide(httpMock);
    httpMock.verify();
  });

  it('reportsWorkspace_showsOperatorAssignmentsEmptyStateWhenNoOperators', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 0 });
    flushAutoReports(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(
      root.querySelector('[data-testid="operator-assignments-total"]')?.textContent?.trim()
    ).toBe('0');
    expect(
      root.querySelector('[data-testid="operator-assignments-unassigned"]')?.textContent?.trim()
    ).toBe('0');
    expect(root.querySelector('[data-testid="operator-assignments-empty"]')?.textContent).toContain(
      'No hay operadores activos registrados.'
    );
    expect(root.querySelectorAll('[data-testid="operator-row"]').length).toBe(0);
    httpMock.verify();
  });

  it('reportsWorkspace_showsOperatorAssignmentsErrorAndKeepsOtherPanels', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: only the operator assignments request fails
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 3 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 50, saleCount: 2 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 500, saleCount: 6 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush(
        { title: 'Error interno', detail: 'No fue posible calcular el reporte.', status: 500 },
        { status: 500, statusText: 'Internal Server Error' }
      );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the operator panel shows the error and other panels keep results
    const panel = root.querySelector(
      '[aria-labelledby="operator-assignments-title"]'
    ) as HTMLElement;
    expect(
      panel.querySelector('[data-testid="operator-assignments-error"]')?.textContent
    ).toContain('No fue posible calcular el reporte.');
    expect(panel.querySelectorAll('[data-testid="operator-row"]').length).toBe(0);
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '3'
    );
    expect(root.querySelector('[data-testid="daily-revenue-amount"]')?.textContent?.trim()).toBe(
      '$50.00'
    );
    expect(root.querySelector('[data-testid="monthly-revenue-amount"]')?.textContent?.trim()).toBe(
      '$500.00'
    );

    // Act: retry recovers the panel
    (root.querySelector('#operator-assignments-refresh') as HTMLButtonElement).click();
    await fixture.whenStable();
    const retryRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/operator-assignments'
    );
    retryRequest.flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(panel.querySelector('[data-testid="operator-assignments-error"]')).toBeNull();
    expect(panel.querySelector('[data-testid="operator-assignments-empty"]')).not.toBeNull();
    flushTopBuyer(httpMock);
    flushTopSellingRide(httpMock);
    httpMock.verify();
  });

  it('reportsWorkspace_autoLoadsTopMonthlyBuyerForParkMonthAndShowsBuyerDetailsInSpanish', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });

    // Act
    const topBuyerRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/top-monthly-buyer'
    );
    topBuyerRequest.flush({
      month: 12,
      year: 2026,
      buyer: {
        buyerId: 'buyer-1',
        fullName: 'Ada Lovelace',
        documentNumber: 'BUY-001',
        ticketCount: 3,
        netAmount: 75.75,
        status: 'Active',
      },
    });
    flushTopSellingRide(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(topBuyerRequest.request.method).toBe('GET');
    expect(topBuyerRequest.request.params.get('month')).toBe('12');
    expect(topBuyerRequest.request.params.get('year')).toBe('2026');
    const panel = root.querySelector('[aria-labelledby="top-buyer-title"]') as HTMLElement;
    expect(panel).not.toBeNull();
    expect(panel.textContent).toContain('Comprador destacado del mes');
    expect(panel.textContent).toContain('Diciembre de 2026');
    expect(root.querySelector('[data-testid="top-buyer-name"]')?.textContent?.trim()).toBe(
      'Ada Lovelace'
    );
    expect(root.querySelector('[data-testid="top-buyer-document"]')?.textContent?.trim()).toBe(
      'Documento: BUY-001'
    );
    expect(root.querySelector('[data-testid="top-buyer-tickets"]')?.textContent?.trim()).toBe('3');
    expect(root.querySelector('[data-testid="top-buyer-amount"]')?.textContent?.trim()).toBe(
      '$75.75'
    );
    expect(root.querySelector('[data-testid="top-buyer-removed"]')).toBeNull();
    httpMock.verify();
  });
  it('reportsWorkspace_showsRemovedBuyerStatusAndTopBuyerEmptyStateInSpanish', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });

    // Act: empty month auto-load
    httpMock
      .expectOne((request) => request.url === '/api/reports/top-monthly-buyer')
      .flush({ month: 12, year: 2026, buyer: null });
    flushTopSellingRide(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: Spanish empty state
    const panel = root.querySelector('[aria-labelledby="top-buyer-title"]') as HTMLElement;
    expect(panel.querySelector('[data-testid="top-buyer-empty"]')?.textContent).toContain(
      'No hubo boletos activos vendidos en Diciembre de 2026.'
    );
    expect(panel.querySelector('[data-testid="top-buyer-result"]')).toBeNull();

    // Act: query a month where the buyer was later removed
    (panel.querySelector('#top-buyer-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    const removedRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/top-monthly-buyer'
    );
    removedRequest.flush({
      month: 12,
      year: 2026,
      buyer: {
        buyerId: 'buyer-2',
        fullName: 'Grace Hopper',
        documentNumber: 'BUY-002',
        ticketCount: 5,
        netAmount: 126.25,
        status: 'Removed',
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: removed status label in Spanish
    expect(panel.querySelector('[data-testid="top-buyer-empty"]')).toBeNull();
    expect(panel.querySelector('[data-testid="top-buyer-removed"]')?.textContent?.trim()).toBe(
      'Eliminado'
    );
    expect(panel.querySelector('[data-testid="top-buyer-name"]')?.textContent?.trim()).toBe(
      'Grace Hopper'
    );
    httpMock.verify();
  });
  it('reportsWorkspace_validatesTopBuyerYearRangeAndReloadsWhenMonthChanges', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    httpMock
      .expectOne((request) => request.url === '/api/reports/top-monthly-buyer')
      .flush({
        month: 12,
        year: 2026,
        buyer: {
          buyerId: 'buyer-1',
          fullName: 'Ada Lovelace',
          documentNumber: 'BUY-001',
          ticketCount: 2,
          netAmount: 40.4,
          status: 'Active',
        },
      });
    flushTopSellingRide(httpMock);
    await fixture.whenStable();
    fixture.detectChanges();
    const panel = root.querySelector('[aria-labelledby="top-buyer-title"]') as HTMLElement;
    expect(panel.querySelector('[data-testid="top-buyer-name"]')?.textContent?.trim()).toBe(
      'Ada Lovelace'
    );

    // Act: out-of-range year is rejected in the client
    setInputValue(panel, '#top-buyer-year', '1999');
    (panel.querySelector('#top-buyer-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(panel.querySelector('.field-error')?.textContent).toContain(
      'El año debe estar entre 2000 y 2100.'
    );
    expect(panel.querySelector('[data-testid="top-buyer-name"]')).toBeNull();
    httpMock.expectNone((request) => request.url === '/api/reports/top-monthly-buyer');

    // Act: a blank year is rejected
    setInputValue(panel, '#top-buyer-year', '');
    (panel.querySelector('#top-buyer-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(panel.querySelector('.field-error')?.textContent).toContain('El año es obligatorio.');
    httpMock.expectNone((request) => request.url === '/api/reports/top-monthly-buyer');

    // Act: a non four-digit year is rejected
    setInputValue(panel, '#top-buyer-year', '2026.5');
    (panel.querySelector('#top-buyer-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(panel.querySelector('.field-error')?.textContent).toContain(
      'El año debe ser un número de 4 dígitos.'
    );
    httpMock.expectNone((request) => request.url === '/api/reports/top-monthly-buyer');

    // Act: a different month reloads the report
    const monthSelect = panel.querySelector('#top-buyer-month') as HTMLSelectElement;
    monthSelect.value = '01';
    monthSelect.dispatchEvent(new Event('change'));
    setInputValue(panel, '#top-buyer-year', '2025');
    (panel.querySelector('#top-buyer-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    const monthRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/top-monthly-buyer'
    );
    monthRequest.flush({
      month: 1,
      year: 2025,
      buyer: {
        buyerId: 'buyer-1',
        fullName: 'Ada Lovelace',
        documentNumber: 'BUY-001',
        ticketCount: 2,
        netAmount: 40.4,
        status: 'Active',
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(monthRequest.request.params.get('month')).toBe('01');
    expect(monthRequest.request.params.get('year')).toBe('2025');
    expect(panel.textContent).toContain('Enero de 2025');
    expect(panel.querySelector('[data-testid="top-buyer-name"]')?.textContent?.trim()).toBe(
      'Ada Lovelace'
    );
    httpMock.verify();
  });

  it('reportsWorkspace_autoLoadsTopSellingRideWithStatusLabelsAndRefreshesManually', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    flushTopBuyer(httpMock);

    // Act: the panel auto-loads
    const initialRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/top-selling-ride'
    );
    initialRequest.flush({
      ride: {
        rideId: 'ride-1',
        name: 'Splash',
        ticketCount: 3,
        netRevenue: 75.75,
        status: 'Inactive',
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const panel = root.querySelector('[aria-labelledby="top-ride-title"]') as HTMLElement;
    expect(initialRequest.request.method).toBe('GET');
    expect(panel).not.toBeNull();
    expect(panel.textContent).toContain('Atracción más vendida a la fecha');
    expect(panel.querySelector('[data-testid="top-ride-name"]')?.textContent?.trim()).toBe(
      'Splash'
    );
    expect(panel.querySelector('[data-testid="top-ride-tickets"]')?.textContent?.trim()).toBe('3');
    expect(panel.querySelector('[data-testid="top-ride-revenue"]')?.textContent?.trim()).toBe(
      '$75.75'
    );
    expect(panel.querySelector('[data-testid="top-ride-status"]')?.textContent?.trim()).toBe(
      'Desactivada'
    );

    // Act: refresh reloads the panel
    const refreshButton = panel.querySelector('#top-ride-refresh') as HTMLButtonElement;
    refreshButton.click();
    refreshButton.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(refreshButton.disabled).toBe(true);
    expect(panel.querySelector('[data-testid="top-ride-loading"]')).not.toBeNull();
    const refreshRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/top-selling-ride'
    );
    refreshRequest.flush({
      ride: {
        rideId: 'ride-2',
        name: 'Splash',
        ticketCount: 6,
        netRevenue: 151.5,
        status: 'Removed',
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(refreshButton.disabled).toBe(false);
    expect(panel.querySelector('[data-testid="top-ride-tickets"]')?.textContent?.trim()).toBe('6');
    expect(panel.querySelector('[data-testid="top-ride-revenue"]')?.textContent?.trim()).toBe(
      '$151.50'
    );
    expect(panel.querySelector('[data-testid="top-ride-status"]')?.textContent?.trim()).toBe(
      'Eliminada'
    );
    httpMock.verify();
  });
  it('reportsWorkspace_showsTopSellingRideEmptyStateAndErrorIsolation', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: only the top selling ride request fails
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 5 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 50, saleCount: 2 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 500, saleCount: 6 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    flushTopBuyer(httpMock);
    httpMock
      .expectOne((request) => request.url === '/api/reports/top-selling-ride')
      .flush(
        { title: 'Error interno', detail: 'No fue posible calcular el reporte.', status: 500 },
        { status: 500, statusText: 'Internal Server Error' }
      );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the panel shows the error and other panels keep results
    const panel = root.querySelector('[aria-labelledby="top-ride-title"]') as HTMLElement;
    expect(panel.querySelector('[data-testid="top-ride-error"]')?.textContent).toContain(
      'No fue posible calcular el reporte.'
    );
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '5'
    );

    // Act: refresh recovers the panel with an empty state
    (panel.querySelector('#top-ride-refresh') as HTMLButtonElement).click();
    await fixture.whenStable();
    const retryRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/top-selling-ride'
    );
    retryRequest.flush({ ride: null });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(panel.querySelector('[data-testid="top-ride-error"]')).toBeNull();
    expect(panel.querySelector('[data-testid="top-ride-empty"]')?.textContent).toContain(
      'Aún no se han vendido boletos activos.'
    );
    httpMock.verify();
  });

  it('reportsWorkspace_showsTopBuyerBackendErrorsAndKeepsOtherPanels', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/reports/context').flush({
      parkDate: '2026-12-16',
      parkTimeZone: 'America/Mexico_City',
      rides: [],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-tickets')
      .flush({ date: '2026-12-16', rideId: null, rideName: null, count: 3 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/daily-revenue')
      .flush({ date: '2026-12-16', netAmount: 50, saleCount: 2 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/monthly-revenue')
      .flush({ month: 12, year: 2026, netAmount: 500, saleCount: 6 });
    httpMock
      .expectOne((request) => request.url === '/api/reports/operator-assignments')
      .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
    flushTopSellingRide(httpMock);

    // Act: the top buyer request fails with Spanish validation feedback
    httpMock
      .expectOne((request) => request.url === '/api/reports/top-monthly-buyer')
      .flush(
        {
          title: 'Datos inválidos',
          detail: 'Revisa los campos del formulario.',
          status: 400,
          errors: { month: ['El mes no es válido. Debe estar entre 1 y 12.'] },
        },
        { status: 400, statusText: 'Bad Request' }
      );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the panel shows the error and other panels keep results
    const panel = root.querySelector('[aria-labelledby="top-buyer-title"]') as HTMLElement;
    expect(panel.querySelector('[data-testid="top-buyer-error"]')?.textContent).toContain(
      'El mes no es válido. Debe estar entre 1 y 12.'
    );
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '3'
    );

    // Act: retry recovers the panel
    (panel.querySelector('#top-buyer-submit') as HTMLButtonElement).click();
    await fixture.whenStable();
    const retryRequest = httpMock.expectOne(
      (request) => request.url === '/api/reports/top-monthly-buyer'
    );
    retryRequest.flush({
      month: 12,
      year: 2026,
      buyer: {
        buyerId: 'buyer-1',
        fullName: 'Ada Lovelace',
        documentNumber: 'BUY-001',
        ticketCount: 2,
        netAmount: 40.4,
        status: 'Active',
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(panel.querySelector('[data-testid="top-buyer-error"]')).toBeNull();
    expect(panel.querySelector('[data-testid="top-buyer-name"]')?.textContent?.trim()).toBe(
      'Ada Lovelace'
    );
    httpMock.verify();
  });
});

function createFixture(): {
  fixture: ComponentFixture<ReportsWorkspace>;
  httpMock: HttpTestingController;
} {
  TestBed.configureTestingModule({
    imports: [ReportsWorkspace],
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: LOCALE_ID, useValue: 'en-US' },
    ],
  });
  const fixture = TestBed.createComponent(ReportsWorkspace);
  fixture.detectChanges();
  return { fixture, httpMock: TestBed.inject(HttpTestingController) };
}

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}

function flushTopBuyer(httpMock: HttpTestingController): void {
  httpMock
    .expectOne((request) => request.url === '/api/reports/top-monthly-buyer')
    .flush({ month: 12, year: 2026, buyer: null });
}

function flushTopSellingRide(httpMock: HttpTestingController): void {
  httpMock
    .expectOne((request) => request.url === '/api/reports/top-selling-ride')
    .flush({ ride: null });
}

function flushAutoReports(httpMock: HttpTestingController): void {
  httpMock
    .expectOne((request) => request.url === '/api/reports/daily-revenue')
    .flush({ date: '2026-12-14', netAmount: 0, saleCount: 0 });
  httpMock
    .expectOne((request) => request.url === '/api/reports/monthly-revenue')
    .flush({ month: 12, year: 2026, netAmount: 0, saleCount: 0 });
  httpMock
    .expectOne((request) => request.url === '/api/reports/operator-assignments')
    .flush({ totalOperators: 0, unassignedOperators: 0, operators: [] });
  flushTopBuyer(httpMock);
  flushTopSellingRide(httpMock);
}
