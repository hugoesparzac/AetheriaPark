import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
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
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect((root.querySelector('#reports-date') as HTMLInputElement).value).toBe('2026-12-14');
    expect(root.querySelector('[data-testid="daily-tickets-count"]')?.textContent?.trim()).toBe(
      '0'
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
    providers: [provideHttpClient(), provideHttpClientTesting()],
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
