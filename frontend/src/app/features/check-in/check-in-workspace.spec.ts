import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, vi } from 'vitest';
import { CheckInTicket } from './check-in.service';
import { CheckInWorkspace } from './check-in-workspace';
import { QrScanner, QrScannerStartResult } from './qr-scanner';

describe('CheckInWorkspace', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('checkInWorkspace_AutoSelectsSingleActiveAssignedRide', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);

    // Act
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const rideSelect = root.querySelector('#check-in-ride') as HTMLSelectElement;
    expect(rideSelect.value).toBe('ride-1');
    expect(rideSelect.textContent).toContain('Carrusel');
    httpMock.verify();
  });

  it('checkInWorkspace_ShowsNoActiveAssignedRidesState', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([]);

    // Act
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('[data-testid="check-in-no-rides"]')?.textContent).toContain(
      'No tienes atracciones activas asignadas.'
    );
    expect((root.querySelector('#check-in-submit') as HTMLButtonElement).disabled).toBe(true);
    expect((root.querySelector('#check-in-camera-toggle') as HTMLButtonElement).disabled).toBe(
      true
    );
    httpMock.verify();
  });

  it('checkInWorkspace_ManualCheckInShowsConfirmationKeepsRideClearsAndRefocusesInput', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = root.querySelector('form') as HTMLFormElement;
    const input = root.querySelector('#check-in-code') as HTMLInputElement;

    // Act
    setInputValue(root, '#check-in-code', '  ap-20261212-aaaaaaaa  ');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const request = httpMock.expectOne('/api/tickets/check-in');
    const payload = request.request.body as {
      rideId: string;
      ticketCode: string;
    };
    request.flush(ticketResponse());
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(payload).toEqual({
      rideId: 'ride-1',
      ticketCode: 'ap-20261212-aaaaaaaa',
    });
    const success = root.querySelector('[data-testid="check-in-success"]') as HTMLElement;
    expect(success.textContent).toContain('AP-20261212-AAAAAAAA');
    expect(success.textContent).toContain('Carrusel');
    expect(success.textContent).toContain('12/12/2026 12:00');
    expect(success.textContent).toContain('Ada Lovelace');
    expect(success.textContent).toContain('BUY-001');
    expect(success.textContent).toContain('12:05');
    expect(root.querySelector('[data-testid="check-in-live"]')?.textContent).toContain(
      'Ingreso validado para el ticket AP-20261212-AAAAAAAA.'
    );
    expect((root.querySelector('#check-in-ride') as HTMLSelectElement).value).toBe('ride-1');
    expect(input.value).toBe('');
    expect(document.activeElement).toBe(input);
    httpMock.verify();
  });

  it('checkInWorkspace_RejectedCheckInShowsSpanishReasonAndKeepsInput', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = root.querySelector('form') as HTMLFormElement;

    // Act
    setInputValue(root, '#check-in-code', 'AP-UNKNOWN-000000');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne('/api/tickets/check-in').flush(
      {
        title: 'Ticket no encontrado',
        detail: 'El ticket no existe o fue cancelado.',
        status: 404,
      },
      { status: 404, statusText: 'Not Found' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('[data-testid="check-in-error"]')?.textContent).toContain(
      'El ticket no existe o fue cancelado.'
    );
    expect(root.querySelector('[data-testid="check-in-success"]')).toBeNull();
    expect((root.querySelector('#check-in-code') as HTMLInputElement).value).toBe(
      'AP-UNKNOWN-000000'
    );
    httpMock.verify();
  });

  it('checkInWorkspace_QrScanAutoSubmitsOncePerScanAndKeepsStationForNextVisitor', async () => {
    // Arrange
    let decode: ((value: string) => void) | undefined;
    const scanner = {
      start: vi.fn(async (_video: HTMLVideoElement, onDecode: (value: string) => void) => {
        decode = onDecode;
        return 'scanning' as const;
      }),
      stop: vi.fn(),
    };
    const { fixture, httpMock } = createFixture(scanner);
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    (root.querySelector('#check-in-camera-toggle') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    decode?.('AP-20261212-QR000001');
    decode?.('AP-20261212-QR000001');
    await fixture.whenStable();
    const firstRequest = httpMock.expectOne('/api/tickets/check-in');
    expect((firstRequest.request.body as { ticketCode: string }).ticketCode).toBe(
      'AP-20261212-QR000001'
    );
    firstRequest.flush(ticketResponse({ ticketCode: 'AP-20261212-QR000001' }));
    await fixture.whenStable();
    fixture.detectChanges();
    decode?.('AP-20261212-QR000001');
    httpMock.expectNone('/api/tickets/check-in');

    // Assert
    expect((root.querySelector('#check-in-ride') as HTMLSelectElement).value).toBe('ride-1');
    expect(root.querySelector('[data-testid="check-in-camera-status"]')?.textContent).toContain(
      'Escáner activo.'
    );
    decode?.('AP-20261212-QR000002');
    await fixture.whenStable();
    httpMock
      .expectOne('/api/tickets/check-in')
      .flush(ticketResponse({ ticketCode: 'AP-20261212-QR000002' }));
    await fixture.whenStable();
    fixture.detectChanges();
    expect((root.querySelector('#check-in-ride') as HTMLSelectElement).value).toBe('ride-1');
    httpMock.verify();
  });

  it('checkInWorkspace_RequiresRideSelectionWithMultipleRides', async () => {
    // Arrange
    const scanner = { start: vi.fn(), stop: vi.fn() };
    const { fixture, httpMock } = createFixture(scanner);
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([
      { id: 'ride-1', name: 'Carrusel' },
      { id: 'ride-2', name: 'Montaña Rusa' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = root.querySelector('form') as HTMLFormElement;
    const rideSelect = root.querySelector('#check-in-ride') as HTMLSelectElement;
    expect(rideSelect.value).toBe('');

    // Act: submit without a station
    setInputValue(root, '#check-in-code', 'AP-20261212-AAAAAAAA');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('#check-in-camera-toggle') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: both controls explain the missing station
    expect(root.querySelector('#check-in-ride-error')?.textContent).toContain(
      'Selecciona una atracción.'
    );
    expect(root.textContent).toContain('Selecciona una atracción antes de activar el escáner.');
    expect(scanner.start).not.toHaveBeenCalled();
    httpMock.expectNone('/api/tickets/check-in');

    // Act: select a station and submit
    rideSelect.value = 'ride-2';
    rideSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const request = httpMock.expectOne('/api/tickets/check-in');
    request.flush(ticketResponse({ rideId: 'ride-2', rideName: 'Montaña Rusa' }));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect((request.request.body as { rideId: string }).rideId).toBe('ride-2');
    expect(root.querySelector('#check-in-ride-error')).toBeNull();
    httpMock.verify();
  });

  it('checkInWorkspace_ClearsPreviousConfirmationWhenNextCheckInStarts', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = root.querySelector('form') as HTMLFormElement;
    setInputValue(root, '#check-in-code', 'AP-20261212-AAAAAAAA');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne('/api/tickets/check-in').flush(ticketResponse());
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('[data-testid="check-in-live"]')?.textContent).toContain(
      'AP-20261212-AAAAAAAA'
    );

    // Act: start another check-in
    setInputValue(root, '#check-in-code', 'AP-20261212-BBBBBBBB');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the previous visitor's approval is gone before the next response
    expect(root.querySelector('[data-testid="check-in-success"]')).toBeNull();
    expect(root.querySelector('[data-testid="check-in-live"]')?.textContent?.trim()).toBe('');
    httpMock.expectOne('/api/tickets/check-in').flush(
      {
        title: 'Ticket no encontrado',
        detail: 'El ticket no existe o fue cancelado.',
        status: 404,
      },
      { status: 404, statusText: 'Not Found' }
    );
    await fixture.whenStable();
    fixture.detectChanges();
    httpMock.verify();
  });

  it('checkInWorkspace_StopsScannerWhenDestroyed', async () => {
    // Arrange
    const scanner = { start: vi.fn(), stop: vi.fn() };
    const { fixture, httpMock } = createFixture(scanner);
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    fixture.destroy();

    // Assert
    expect(scanner.stop).toHaveBeenCalled();
    httpMock.verify();
  });

  it('checkInWorkspace_ScansDuringFlightThenRetriesSameCodeAfterRejection', async () => {
    // Arrange
    let decode: ((value: string) => void) | undefined;
    const scanner = {
      start: vi.fn(async (_video: HTMLVideoElement, onDecode: (value: string) => void) => {
        decode = onDecode;
        return 'scanning' as const;
      }),
      stop: vi.fn(),
    };
    const { fixture, httpMock } = createFixture(scanner);
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('#check-in-camera-toggle') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: first scan starts a request; duplicate scans while in flight are ignored
    decode?.('AP-20261212-CCCCCCCC');
    await fixture.whenStable();
    const firstRequest = httpMock.expectOne('/api/tickets/check-in');
    decode?.('AP-20261212-CCCCCCCC');
    decode?.('AP-20261212-DDDDDDDD');
    httpMock.expectNone('/api/tickets/check-in');
    firstRequest.flush(
      {
        title: 'Ticket no encontrado',
        detail: 'El ticket no existe o fue cancelado.',
        status: 404,
      },
      { status: 404, statusText: 'Not Found' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: the same code can be retried after the rejection
    decode?.('AP-20261212-CCCCCCCC');
    await fixture.whenStable();
    httpMock
      .expectOne('/api/tickets/check-in')
      .flush(ticketResponse({ ticketCode: 'AP-20261212-CCCCCCCC' }));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('[data-testid="check-in-success"]')?.textContent).toContain(
      'AP-20261212-CCCCCCCC'
    );
    httpMock.verify();
  });

  it('checkInWorkspace_ShowsCameraStartingAndErrorStates', async () => {
    // Arrange
    let resolveStart: ((value: QrScannerStartResult) => void) | undefined;
    const start = vi
      .fn<() => Promise<QrScannerStartResult>>()
      .mockImplementationOnce(
        () =>
          new Promise<QrScannerStartResult>((resolve) => {
            resolveStart = resolve;
          })
      )
      .mockResolvedValueOnce('error');
    const scanner = { start, stop: vi.fn() };
    const { fixture, httpMock } = createFixture(scanner);
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const toggle = root.querySelector('#check-in-camera-toggle') as HTMLButtonElement;

    // Act: acquisition is pending
    toggle.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const startingMessage = root.querySelector(
      '[data-testid="check-in-camera-status"]'
    )?.textContent;
    resolveStart?.('error');
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(startingMessage).toContain('Solicitando permiso de cámara');
    expect(root.querySelector('[data-testid="check-in-camera-status"]')?.textContent).toContain(
      'No se pudo iniciar la cámara.'
    );

    // Act: a second attempt reports the error state
    toggle.click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('[data-testid="check-in-camera-status"]')?.textContent).toContain(
      'No se pudo iniciar la cámara.'
    );
    httpMock.verify();
  });

  it('checkInWorkspace_ClearsStaleSelectionWhenRidesRefresh', async () => {
    // Arrange
    const { fixture, httpMock } = createFixture();
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([
      { id: 'ride-1', name: 'Carrusel' },
      { id: 'ride-2', name: 'Montaña Rusa' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#check-in-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-2';
    rideSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    // Act
    (root.querySelector('#check-in-refresh') as HTMLButtonElement).click();
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-3', name: 'Rueda' }]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect((root.querySelector('#check-in-ride') as HTMLSelectElement).value).toBe('ride-3');
    httpMock.verify();
  });

  it('checkInWorkspace_ReportsCameraDeniedUnavailableAndStoppedWithManualFallback', async () => {
    // Arrange
    const start = vi
      .fn<() => Promise<QrScannerStartResult>>()
      .mockResolvedValueOnce('denied')
      .mockResolvedValueOnce('unavailable')
      .mockResolvedValueOnce('scanning');
    const scanner = { start, stop: vi.fn() };
    const { fixture, httpMock } = createFixture(scanner);
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/tickets/check-in/rides').flush([{ id: 'ride-1', name: 'Carrusel' }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const toggle = root.querySelector('#check-in-camera-toggle') as HTMLButtonElement;
    const manualInput = root.querySelector('#check-in-code') as HTMLInputElement;

    // Act: permission denied
    toggle.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const deniedMessage = root.querySelector('[data-testid="check-in-camera-status"]')?.textContent;

    // Act: camera unavailable
    toggle.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const unavailableMessage = root.querySelector(
      '[data-testid="check-in-camera-status"]'
    )?.textContent;

    // Act: scanner starts, then stops
    toggle.click();
    await fixture.whenStable();
    fixture.detectChanges();
    toggle.click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(deniedMessage).toContain('Permiso de cámara denegado.');
    expect(unavailableMessage).toContain('Cámara no disponible.');
    expect(root.querySelector('[data-testid="check-in-camera-status"]')?.textContent).toContain(
      'Escáner detenido.'
    );
    expect(scanner.stop).toHaveBeenCalled();
    expect(manualInput.disabled).toBe(false);
    httpMock.verify();
  });
});

function createFixture(scanner = { start: vi.fn(), stop: vi.fn() }): {
  fixture: ComponentFixture<CheckInWorkspace>;
  httpMock: HttpTestingController;
} {
  TestBed.configureTestingModule({
    imports: [CheckInWorkspace],
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: QrScanner, useValue: scanner },
    ],
  });
  const fixture = TestBed.createComponent(CheckInWorkspace);
  fixture.detectChanges();
  return { fixture, httpMock: TestBed.inject(HttpTestingController) };
}

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}

function ticketResponse(overrides: Partial<CheckInTicket> = {}): CheckInTicket {
  return {
    ticketId: 'ticket-1',
    ticketCode: 'AP-20261212-AAAAAAAA',
    rideId: 'ride-1',
    rideName: 'Carrusel',
    usageDate: '2026-12-12',
    usageTime: '12:00:00',
    buyerFirstName: 'Ada',
    buyerLastName: 'Lovelace',
    buyerDocumentNumber: 'BUY-001',
    checkedInAt: '2026-12-12T18:05:00+00:00',
    parkTimeZone: 'America/Mexico_City',
    ...overrides,
  };
}
