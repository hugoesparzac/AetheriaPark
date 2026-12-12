import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, vi } from 'vitest';
import { createQrMatrix } from './qr-code';
import { SaleTicketSummary } from './sale.service';
import { SalesWorkspace } from './sales-workspace';

describe('SalesWorkspace', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('salesWorkspace_SearchesAndSelectsBuyer', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: search for a buyer
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-buyer-search', '  ada  ');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales/buyers?search=ada').flush([
      {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-001',
        email: 'ada@example.com',
        phone: '555-0100',
      },
      {
        id: 'buyer-2',
        firstName: 'Grace',
        lastName: 'Hopper',
        documentNumber: 'BUY-002',
        email: null,
        phone: null,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the matching buyers are rendered with their details
    const options = root.querySelectorAll(
      '[data-testid="sales-buyer-option"]'
    ) as NodeListOf<HTMLElement>;
    expect(options.length).toBe(2);
    expect(options[0].textContent).toContain('Ada Lovelace');
    expect(options[0].textContent).toContain('BUY-001');

    // Act: select the first buyer
    (options[0].querySelector('[data-testid="select-sales-buyer"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: the buyer is selected
    expect(
      (root.querySelector('[data-testid="selected-buyer"]') as HTMLElement).textContent
    ).toContain('Ada Lovelace');
    httpMock.verify();
  });

  it('salesWorkspace_QuickRegistersBuyerWithSpanishValidation', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const form = root.querySelector('form') as HTMLFormElement;

    // Act: submit the empty form
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const emptySubmitText = root.textContent as string;

    // Assert: all required messages render and focus moves to the first error
    expect(emptySubmitText).toContain('Ingresa el nombre del comprador.');
    expect(emptySubmitText).toContain('Ingresa el apellido del comprador.');
    expect(emptySubmitText).toContain('Ingresa el número de documento.');
    expect(document.activeElement?.id).toBe('sales-buyer-first-name');
    expect(
      (root.querySelector('#sales-buyer-first-name') as HTMLInputElement).getAttribute(
        'aria-describedby'
      )
    ).toBe('sales-buyer-first-name-error');

    // Act: submit an overly long name
    setInputValue(root, '#sales-buyer-first-name', 'a'.repeat(101));
    setInputValue(root, '#sales-buyer-last-name', 'Hopper');
    setInputValue(root, '#sales-buyer-document', 'BUY-REAL-001');
    setInputValue(root, '#sales-buyer-email', 'grace@example.com');
    setInputValue(root, '#sales-buyer-phone', '555-0200');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the length message renders
    expect(root.textContent).toContain('El nombre no debe superar 100 caracteres.');

    // Act: submit a malformed email
    setInputValue(root, '#sales-buyer-first-name', 'Grace');
    setInputValue(root, '#sales-buyer-email', 'correo-invalido');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the email message renders
    expect(root.textContent).toContain('Ingresa un correo electrónico válido.');

    // Act: submit a valid registration
    setInputValue(root, '#sales-buyer-first-name', '  Grace  ');
    setInputValue(root, '#sales-buyer-last-name', '  Hopper  ');
    setInputValue(root, '#sales-buyer-document', '  BUY-REAL-001  ');
    setInputValue(root, '#sales-buyer-email', '  grace@example.com  ');
    setInputValue(root, '#sales-buyer-phone', '  555-0200  ');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const createRequest = httpMock.expectOne({
      method: 'POST',
      url: '/api/sales/buyers',
    });
    const payload = createRequest.request.body as {
      firstName: string;
      lastName: string;
      documentNumber: string;
      email: string | null;
      phone: string | null;
    };
    createRequest.flush({
      id: 'buyer-real-1',
      firstName: 'Grace',
      lastName: 'Hopper',
      documentNumber: 'BUY-REAL-001',
      email: 'grace@example.com',
      phone: '555-0200',
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the payload is trimmed and the buyer is selected
    expect(payload).toEqual({
      firstName: 'Grace',
      lastName: 'Hopper',
      documentNumber: 'BUY-REAL-001',
      email: 'grace@example.com',
      phone: '555-0200',
    });
    expect(
      (root.querySelector('[data-testid="selected-buyer"]') as HTMLElement).textContent
    ).toContain('Grace Hopper');
    expect(root.textContent).toContain('Comprador registrado.');
    httpMock.verify();
  });

  it('salesWorkspace_InvalidatesSlotsWhenRideOrDateChanges', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([
      { id: 'ride-1', name: 'Carrusel', ticketPrice: 20 },
      { id: 'ride-2', name: 'Montaña Rusa', ticketPrice: 30 },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const firstDate = '2026-12-08';
    setInputValue(root, '#sales-date', firstDate);
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${firstDate}`).flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelectorAll('[data-testid="sales-slot"]').length).toBe(1);

    // Act: change the date after querying
    const secondDate = '2026-12-09';
    setInputValue(root, '#sales-date', secondDate);
    fixture.detectChanges();

    // Assert: the previously loaded slots are gone
    expect(root.querySelectorAll('[data-testid="sales-slot"]').length).toBe(0);

    // Act: query the second date, then change the ride before the response arrives
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    const staleRequest = httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${secondDate}`);
    rideSelect.value = 'ride-2';
    rideSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    staleRequest.flush([
      {
        startTime: '11:00:00',
        endTime: '11:30:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the stale response is discarded
    expect(root.querySelectorAll('[data-testid="sales-slot"]').length).toBe(0);
    httpMock.verify();
  });

  it('salesWorkspace_ClearingSearchDiscardsInFlightResults', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: start a search, then clear the field before the response arrives
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-buyer-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    const staleSearch = httpMock.expectOne('/api/sales/buyers?search=ada');
    setInputValue(root, '#sales-buyer-search', '');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    staleSearch.flush([
      {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-001',
        email: 'ada@example.com',
        phone: '555-0100',
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the stale response does not repopulate the results
    expect(root.querySelectorAll('[data-testid="sales-buyer-option"]').length).toBe(0);
    httpMock.verify();
  });

  it('salesWorkspace_LimitsCartToSlotCapacityAndRemovesTickets', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const saleDate = '2026-12-08';
    setInputValue(root, '#sales-date', saleDate);
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`).flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 1,
        remaining: 1,
        isPast: false,
      },
      {
        startTime: '10:30:00',
        endTime: '11:00:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: add the single-capacity slot once
    const slotButtons = root.querySelectorAll(
      '[data-testid="sales-slot"] button'
    ) as NodeListOf<HTMLButtonElement>;
    slotButtons[0].click();
    fixture.detectChanges();

    // Assert: the slot is exhausted by the cart and cannot be added again
    const updatedSlots = root.querySelectorAll(
      '[data-testid="sales-slot"]'
    ) as NodeListOf<HTMLElement>;
    expect(updatedSlots[0].textContent).toContain('Sin lugares disponibles');
    expect((updatedSlots[0].querySelector('button') as HTMLButtonElement).disabled).toBe(true);
    expect(root.querySelectorAll('[data-testid="cart-ticket"]').length).toBe(1);

    // Act: add a ticket from another slot
    (updatedSlots[1].querySelector('button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(root.querySelectorAll('[data-testid="cart-ticket"]').length).toBe(2);

    // Act: remove the first ticket
    const removeButton = root.querySelector(
      '[data-testid="cart-ticket"] button'
    ) as HTMLButtonElement;
    removeButton.click();
    fixture.detectChanges();
    expect(root.querySelectorAll('[data-testid="cart-ticket"]').length).toBe(1);

    // Act: clear the cart
    (root.querySelector('.cart-header button') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: the cart is empty and hidden
    expect(root.querySelectorAll('[data-testid="cart-ticket"]').length).toBe(0);
    expect(root.querySelector('.cart-panel')).toBeNull();
    httpMock.verify();
  });

  it('salesWorkspace_QuickRegisterSurfacesServerErrors', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    setInputValue(root, '#sales-buyer-first-name', 'Ada');
    setInputValue(root, '#sales-buyer-last-name', 'Lovelace');
    setInputValue(root, '#sales-buyer-document', 'BUY-DUP-001');
    const form = root.querySelector('form') as HTMLFormElement;

    // Act: server rejects the document as duplicated
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const duplicateRequest = httpMock.expectOne({
      method: 'POST',
      url: '/api/sales/buyers',
    });
    duplicateRequest.flush(
      {
        title: 'Documento duplicado',
        detail: 'Ya existe un comprador con ese documento.',
        status: 409,
      },
      { status: 409, statusText: 'Conflict' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the Spanish detail is surfaced
    expect(root.textContent).toContain('Ya existe un comprador con ese documento.');

    // Act: server rejects a field value
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const invalidRequest = httpMock.expectOne({
      method: 'POST',
      url: '/api/sales/buyers',
    });
    invalidRequest.flush(
      {
        title: 'Datos inválidos',
        detail: 'Revisa los campos del formulario.',
        status: 400,
        errors: { DocumentNumber: ['El número de documento no es válido.'] },
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the first field error is preferred over the generic detail
    expect(root.textContent).toContain('El número de documento no es válido.');
    httpMock.verify();
  });

  it('salesWorkspace_RetainsCartWhenSaleFails', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-buyer-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales/buyers?search=ada').flush([
      {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-001',
        email: 'ada@example.com',
        phone: '555-0100',
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="select-sales-buyer"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const saleDate = '2026-12-08';
    setInputValue(root, '#sales-date', saleDate);
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`).flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="sales-slot"] button') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Act: the sale is rejected by the server
    (root.querySelector('#submit-sale') as HTMLButtonElement).click();
    const saleRequest = httpMock.expectOne({ method: 'POST', url: '/api/sales' });
    saleRequest.flush(
      {
        title: 'Franja no disponible',
        detail: 'La franja seleccionada ya no tiene capacidad disponible.',
        status: 409,
      },
      { status: 409, statusText: 'Conflict' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the cart is retained and the summary is not shown
    expect(root.textContent).toContain('La franja seleccionada ya no tiene capacidad disponible.');
    expect(root.querySelectorAll('[data-testid="cart-ticket"]').length).toBe(1);
    expect(root.querySelector('[data-testid="sale-summary"]')).toBeNull();

    // Act: the server rejects the retry with field errors
    (root.querySelector('#submit-sale') as HTMLButtonElement).click();
    const invalidRequest = httpMock.expectOne({ method: 'POST', url: '/api/sales' });
    invalidRequest.flush(
      {
        title: 'Datos inválidos',
        detail: 'Revisa los campos del formulario.',
        status: 400,
        errors: { Tickets: ['La venta no debe superar 50 tickets.'] },
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the specific field error is surfaced instead of the generic detail
    expect(root.textContent).toContain('La venta no debe superar 50 tickets.');
    httpMock.verify();
  });

  it('salesWorkspace_CapsCartAtFiftyTickets', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const saleDate = '2026-12-08';
    setInputValue(root, '#sales-date', saleDate);
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`).flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 100,
        remaining: 100,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const addButton = root.querySelector('[data-testid="sales-slot"] button') as HTMLButtonElement;

    // Act: add the maximum number of tickets and try one more
    for (let index = 0; index < 50; index++) {
      addButton.click();
    }

    addButton.click();
    fixture.detectChanges();

    // Assert: the cart stops at fifty and explains the cap in Spanish
    expect(root.querySelectorAll('[data-testid="cart-ticket"]').length).toBe(50);
    expect(root.textContent).toContain('La venta no debe superar 50 tickets.');
    httpMock.verify();
  });

  it('salesWorkspace_RequiresBuyerBeforeSubmitting', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const saleDate = '2026-12-08';
    setInputValue(root, '#sales-date', saleDate);
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`).flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="sales-slot"] button') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Act
    (root.querySelector('#submit-sale') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: no request is issued without a buyer
    expect(root.textContent).toContain('Selecciona o registra un comprador.');
    httpMock.expectNone({ method: 'POST', url: '/api/sales' });
    httpMock.verify();
  });

  it('salesWorkspace_UsesParkDateForWindowAndDefault', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the form defaults to the park date with window bounds
    const dateInput = root.querySelector('#sales-date') as HTMLInputElement;
    expect(dateInput.value).toBe('2026-12-07');
    expect(dateInput.min).toBe('2026-12-07');
    expect(dateInput.max).toBe('2026-12-14');

    // Act: query a date outside the window
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    setInputValue(root, '#sales-date', '2026-12-15');
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: the query is blocked in Spanish without a request
    expect(root.textContent).toContain('La fecha debe estar dentro de los próximos 7 días.');
    httpMock.expectNone('/api/sales/rides/ride-1/slots?date=2026-12-15');

    // Act: query the last day of the window
    setInputValue(root, '#sales-date', '2026-12-14');
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-14').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the boundary date is accepted
    expect(root.textContent).toContain('No hay franjas disponibles para esa fecha.');
    httpMock.verify();
  });

  it('salesWorkspace_RetriesParkContextAfterFailure', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    httpMock
      .expectOne('/api/sales/context')
      .flush('error', { status: 500, statusText: 'Server Error' });
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    httpMock.expectOne('/api/sales?page=1&pageSize=10').flush(emptySalesPage());
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the failure is announced and can be retried
    expect(root.textContent).toContain('No se pudo cargar la fecha del parque.');
    const retryButton = root.querySelector('#retry-context') as HTMLButtonElement;
    expect(retryButton).not.toBeNull();
    expect((root.querySelector('#sales-date') as HTMLInputElement).value).toBe('');
    expect((root.querySelector('#load-slots') as HTMLButtonElement).disabled).toBe(true);

    // Act: retry the context request
    retryButton.click();
    httpMock.expectOne('/api/sales/context').flush({
      parkDate: '2026-12-07',
      windowEndDate: '2026-12-14',
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the date defaults and slot queries are enabled
    expect((root.querySelector('#sales-date') as HTMLInputElement).value).toBe('2026-12-07');
    expect((root.querySelector('#load-slots') as HTMLButtonElement).disabled).toBe(false);
    expect(root.querySelector('#retry-context')).toBeNull();
    httpMock.verify();
  });

  it('salesWorkspace_RefreshesContextWhenSlotQueryFallsOutsideWindow', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    setInputValue(root, '#sales-date', '2026-12-14');

    // Act: the cached window has expired on the server
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-14').flush(
      {
        title: 'Fecha fuera de ventana',
        detail: 'La fecha de consulta debe estar entre la fecha actual del parque.',
        status: 400,
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the window message renders and the context is refreshed
    expect(root.textContent).toContain('La fecha del parque cambió.');
    httpMock.expectOne('/api/sales/context').flush({
      parkDate: '2026-12-08',
      windowEndDate: '2026-12-15',
    });
    await fixture.whenStable();
    fixture.detectChanges();
    expect((root.querySelector('#sales-date') as HTMLInputElement).min).toBe('2026-12-08');
    httpMock.verify();
  });

  it('salesWorkspace_ShowsBackendDetailForUnavailableSlots', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    setInputValue(root, '#sales-date', '2026-12-08');

    // Act: the ride becomes unavailable
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-08').flush(
      {
        title: 'Atracción no disponible',
        detail: 'La atracción no está disponible para la venta.',
        status: 400,
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the backend detail is shown and the context is not refreshed
    expect(root.textContent).toContain('La atracción no está disponible para la venta.');
    httpMock.expectNone('/api/sales/context');
    httpMock.verify();
  });

  it('salesWorkspace_ShowsEmptyStateWithoutActiveAssignedRides', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);

    // Act
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.textContent).toContain('No tienes atracciones activas asignadas.');
    expect(root.querySelector('#sales-ride')).toBeNull();
    expect(root.querySelector('#load-slots')).toBeNull();
    httpMock.verify();
  });

  it('salesWorkspace_FlagsOutOfWindowOutOfHoursAndFullSlots', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([
      {
        id: 'ride-1',
        name: 'Carrusel',
        ticketPrice: 20,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const loadSlotsButton = root.querySelector('#load-slots') as HTMLButtonElement;

    // Act: date beyond the seven-day window
    setInputValue(root, '#sales-date', '2026-12-15');
    loadSlotsButton.click();
    fixture.detectChanges();
    const outOfWindowText = root.textContent as string;

    // Act: valid date at the seven-day boundary without slots
    const noSlotsDate = '2026-12-14';
    setInputValue(root, '#sales-date', noSlotsDate);
    loadSlotsButton.click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${noSlotsDate}`).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const noSlotsText = root.textContent as string;

    // Act: available date with a full and an open slot
    const slotsDate = '2026-12-10';
    setInputValue(root, '#sales-date', slotsDate);
    loadSlotsButton.click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${slotsDate}`).flush([
      {
        startTime: '09:00:00',
        endTime: '09:30:00',
        capacity: 2,
        remaining: 2,
        isPast: true,
      },
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 2,
        remaining: 0,
        isPast: false,
      },
      {
        startTime: '10:30:00',
        endTime: '11:00:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(outOfWindowText).toContain('La fecha debe estar dentro de los próximos 7 días.');
    expect(noSlotsText).toContain('No hay franjas disponibles para esa fecha.');
    const slots = root.querySelectorAll('[data-testid="sales-slot"]') as NodeListOf<HTMLElement>;
    expect(slots.length).toBe(3);
    expect(slots[0].textContent).toContain('09:00');
    expect(slots[0].textContent).toContain('Ya pasó');
    const pastSlotButton = slots[0].querySelector('button') as HTMLButtonElement;
    expect(pastSlotButton.disabled).toBe(true);
    expect(slots[1].textContent).toContain('10:00');
    expect(slots[1].textContent).toContain('Agotado');
    const fullSlotButton = slots[1].querySelector('button') as HTMLButtonElement;
    expect(fullSlotButton.disabled).toBe(true);
    expect(slots[2].textContent).toContain('2 lugares disponibles');
    const openSlotButton = slots[2].querySelector('button') as HTMLButtonElement;
    expect(openSlotButton.disabled).toBe(false);
    expect(openSlotButton.getAttribute('aria-label')).toContain('Agregar franja 10:30 a 11:00');
    expect(pastSlotButton.getAttribute('aria-label')).toContain('Agregar franja 09:00 a 09:30');

    // Act: attempt to add the past slot
    pastSlotButton.click();
    fixture.detectChanges();

    // Assert: no ticket was added
    expect(root.querySelectorAll('[data-testid="cart-ticket"]').length).toBe(0);
    httpMock.verify();
  });

  it('salesWorkspace_ClearsSaleSuccessWhenStartingAnotherSale', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    setInputValue(root, '#sales-buyer-first-name', 'Ada');
    setInputValue(root, '#sales-buyer-last-name', 'Lovelace');
    setInputValue(root, '#sales-buyer-document', 'BUY-NEW-001');
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/sales/buyers' }).flush({
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-NEW-001',
      email: null,
      phone: null,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const saleDate = '2026-12-08';
    setInputValue(root, '#sales-date', saleDate);
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    const slot = {
      startTime: '10:00:00',
      endTime: '10:30:00',
      capacity: 2,
      remaining: 2,
      isPast: false,
    };
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`).flush([slot]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="sales-slot"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    (root.querySelector('#submit-sale') as HTMLButtonElement).click();
    httpMock.expectOne({ method: 'POST', url: '/api/sales' }).flush({
      id: 'sale-1',
      buyer: {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-NEW-001',
        email: null,
        phone: null,
      },
      saleDate: '2026-12-08T18:00:00Z',
      totalAmount: 20,
      tickets: [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261208-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: saleDate,
          usageTime: '10:00:00',
          unitPrice: 20,
        },
      ],
    });
    await fixture.whenStable();
    httpMock.expectOne('/api/sales?page=1&pageSize=10').flush(emptySalesPage());
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`).flush([slot]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('[data-testid="sale-success"]')).not.toBeNull();

    // Act: start another sale with a new ticket
    (root.querySelector('[data-testid="sales-slot"] button') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: the previous confirmation is cleared
    expect(root.querySelector('[data-testid="sale-success"]')).toBeNull();
    expect(root.querySelector('[data-testid="sale-summary"]')).toBeNull();
    httpMock.verify();
  });

  it('salesWorkspace_HasNoBuyerEditOrDeleteControls', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-buyer-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales/buyers?search=ada').flush([
      {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-001',
        email: 'ada@example.com',
        phone: '555-0100',
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    const option = root.querySelector('[data-testid="sales-buyer-option"]') as HTMLElement;
    expect(option).not.toBeNull();
    const optionButtons = Array.from(option.querySelectorAll('button')).map((button) =>
      button.textContent?.trim()
    );

    // Assert: the buyer option exposes only the select action
    expect(optionButtons).toEqual(['Seleccionar']);
    expect(option.querySelectorAll('input, select, textarea').length).toBe(0);
    expect(root.querySelectorAll('[data-testid*="edit"], [data-testid*="delete"]').length).toBe(0);
    httpMock.verify();
  });

  it('salesWorkspace_BuildsMultiTicketSaleAndDisplaysSummary', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([
      {
        id: 'ride-1',
        name: 'Carrusel',
        ticketPrice: 20,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    setInputValue(root, '#sales-buyer-first-name', 'Ada');
    setInputValue(root, '#sales-buyer-last-name', 'Lovelace');
    setInputValue(root, '#sales-buyer-document', 'BUY-MULTI-001');
    setInputValue(root, '#sales-buyer-email', 'ada@example.com');
    setInputValue(root, '#sales-buyer-phone', '555-0300');
    const buyerForm = root.querySelector('form') as HTMLFormElement;
    buyerForm.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/sales/buyers' }).flush({
      id: 'buyer-multi',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-MULTI-001',
      email: 'ada@example.com',
      phone: '555-0300',
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    const saleDate = '2026-12-08';
    setInputValue(root, '#sales-date', saleDate);
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`).flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
      {
        startTime: '10:30:00',
        endTime: '11:00:00',
        capacity: 2,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    let addButtons = root.querySelectorAll(
      '[data-testid="sales-slot"] button'
    ) as NodeListOf<HTMLButtonElement>;
    addButtons[0].click();
    fixture.detectChanges();
    addButtons = root.querySelectorAll(
      '[data-testid="sales-slot"] button'
    ) as NodeListOf<HTMLButtonElement>;
    addButtons[1].click();
    fixture.detectChanges();
    const cartTickets = root.querySelectorAll('[data-testid="cart-ticket"]');
    const cartText = root.textContent as string;

    // Act: click twice to verify the first submission is not duplicated
    (root.querySelector('#submit-sale') as HTMLButtonElement).click();
    (root.querySelector('#submit-sale') as HTMLButtonElement).click();
    fixture.detectChanges();
    const slotsDuringSave = root.querySelectorAll(
      '[data-testid="sales-slot"] button'
    ) as NodeListOf<HTMLButtonElement>;
    expect(Array.from(slotsDuringSave).every((button) => button.disabled)).toBe(true);
    const cartButtonsDuringSave = root.querySelectorAll(
      '[data-testid="cart-ticket"] button, .cart-header button'
    ) as NodeListOf<HTMLButtonElement>;
    expect(cartButtonsDuringSave.length).toBe(3);
    expect(Array.from(cartButtonsDuringSave).every((button) => button.disabled)).toBe(true);
    await fixture.whenStable();
    const saleRequest = httpMock.expectOne({ method: 'POST', url: '/api/sales' });
    const payload = saleRequest.request.body as {
      buyerId: string;
      tickets: { rideId: string; usageDate: string; usageTime: string }[];
    };
    saleRequest.flush({
      id: 'sale-multi',
      buyer: {
        id: 'buyer-multi',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-MULTI-001',
        email: 'ada@example.com',
        phone: '555-0300',
      },
      saleDate: '2026-12-07T18:00:00Z',
      totalAmount: 40,
      tickets: [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261207-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: saleDate,
          usageTime: '10:00:00',
          unitPrice: 20,
        },
        {
          id: 'ticket-2',
          ticketCode: 'AP-20261207-BBBBBBBB',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: saleDate,
          usageTime: '10:30:00',
          unitPrice: 20,
        },
      ],
    });
    await fixture.whenStable();
    httpMock.expectOne('/api/sales?page=1&pageSize=10').flush(emptySalesPage());
    const slotRefresh = httpMock.expectOne(`/api/sales/rides/ride-1/slots?date=${saleDate}`);
    slotRefresh.flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 2,
        remaining: 1,
        isPast: false,
      },
      {
        startTime: '10:30:00',
        endTime: '11:00:00',
        capacity: 2,
        remaining: 1,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(cartTickets.length).toBe(2);
    expect(cartText).toContain('Total: $40.00');
    expect(cartText).toContain('08/12/2026');
    const refreshedSlots = root.querySelectorAll(
      '[data-testid="sales-slot"]'
    ) as NodeListOf<HTMLElement>;
    expect(refreshedSlots[0].textContent).toContain('1 lugares disponibles');
    expect(payload).toEqual({
      buyerId: 'buyer-multi',
      tickets: [
        { rideId: 'ride-1', usageDate: saleDate, usageTime: '10:00:00' },
        { rideId: 'ride-1', usageDate: saleDate, usageTime: '10:30:00' },
      ],
    });
    const saleSuccess = root.querySelector('[data-testid="sale-success"]') as HTMLElement;
    expect(saleSuccess.textContent).toContain('Venta registrada.');
    expect(saleSuccess.closest('form')).toBeNull();
    expect(document.activeElement?.id).toBe('sale-summary-title');
    const summary = root.querySelector('[data-testid="sale-summary"]') as HTMLElement;
    expect(summary.textContent).toContain('Ada Lovelace');
    expect(summary.textContent).toContain('40.00');
    expect(summary.textContent).toContain('AP-20261207-AAAAAAAA');
    expect(summary.textContent).toContain('AP-20261207-BBBBBBBB');
    expect(summary.textContent).toContain('Carrusel');
    expect(summary.textContent).toContain('10:00');
    expect(summary.textContent).toContain('08/12/2026');

    // Act: preview all vouchers from the completed sale
    (root.querySelector('[data-testid="preview-sale-vouchers"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: both tickets render their own QR payload
    const completedQrCodes = root.querySelectorAll(
      '[data-testid="voucher-preview"] [data-testid="voucher-qr"]'
    );
    expect(completedQrCodes.length).toBe(2);
    expect(completedQrCodes[0].getAttribute('data-qr-payload')).toBe('AP-20261207-AAAAAAAA');
    expect(completedQrCodes[1].getAttribute('data-qr-payload')).toBe('AP-20261207-BBBBBBBB');
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();

    // Act: select a different buyer after the completed sale
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-buyer-search', 'grace');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales/buyers?search=grace').flush([
      {
        id: 'buyer-grace',
        firstName: 'Grace',
        lastName: 'Hopper',
        documentNumber: 'BUY-002',
        email: null,
        phone: null,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="select-sales-buyer"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: the previous sale summary is cleared
    expect(root.querySelector('[data-testid="sale-summary"]')).toBeNull();
    expect(root.querySelector('[data-testid="sale-success"]')).toBeNull();
    httpMock.verify();
  });

  it('salesWorkspace_ListsPagedSalesWithSpanishEmptyStateAndSearch', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: no recorded sales shows the default Spanish empty state
    expect(
      (root.querySelector('[data-testid="sales-history-empty"]') as HTMLElement).textContent
    ).toContain('No hay ventas registradas.');

    // Act: search for a buyer
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', '  ada  ');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    const items = Array.from({ length: 10 }, (_, index) => ({
      id: `sale-${index}`,
      buyerFullName: index === 0 ? 'Ada Lovelace' : `Comprador ${index}`,
      buyerDocumentNumber: `DOC-${index}`,
      saleDate: '2026-12-11T18:30:00Z',
      totalAmount: 20 + index,
      ticketCount: 1,
    }));
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
      items,
      page: 1,
      pageSize: 10,
      totalCount: 11,
      totalPages: 2,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: matching sales render and the pager shows the range
    const rows = root.querySelectorAll('[data-testid="sale-history-item"]');
    expect(rows.length).toBe(10);
    expect(rows[0].textContent).toContain('Ada Lovelace');
    expect(rows[0].textContent).toContain('DOC-0');
    expect(rows[0].textContent).toContain('11/12/2026 18:30');
    expect((root.querySelector('app-pagination') as HTMLElement).textContent).toContain(
      'Mostrando 1–10 de 11'
    );

    // Act: go to the next page
    const nextButton = Array.from(root.querySelectorAll('app-pagination button')).find(
      (button) => button.textContent?.trim() === 'Siguiente'
    ) as HTMLButtonElement;
    nextButton.click();
    httpMock.expectOne('/api/sales?page=2&pageSize=10&search=ada').flush({
      items: [{ ...items[0], id: 'sale-10' }],
      page: 2,
      pageSize: 10,
      totalCount: 11,
      totalPages: 2,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the second page replaces the list
    expect(root.querySelectorAll('[data-testid="sale-history-item"]').length).toBe(1);

    // Act: change the page size
    const sizeSelect = root.querySelector('app-pagination select') as HTMLSelectElement;
    sizeSelect.value = '30';
    sizeSelect.dispatchEvent(new Event('change'));
    httpMock.expectOne('/api/sales?page=1&pageSize=30&search=ada').flush({
      items,
      page: 1,
      pageSize: 30,
      totalCount: 11,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the listing resets to the first page
    expect(root.querySelectorAll('[data-testid="sale-history-item"]').length).toBe(10);

    // Act: search without matches
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', 'zzz');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales?page=1&pageSize=30&search=zzz').flush({
      items: [],
      page: 1,
      pageSize: 30,
      totalCount: 0,
      totalPages: 0,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the search empty state replaces the list
    expect(
      (root.querySelector('[data-testid="sales-history-empty"]') as HTMLElement).textContent
    ).toContain('No se encontraron ventas con ese criterio.');

    // Act: the next history request fails
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', 'error');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock
      .expectOne('/api/sales?page=1&pageSize=30&search=error')
      .flush('error', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the Spanish load error replaces the stale empty state
    expect(root.textContent).toContain(
      'No se pudo cargar el historial de ventas. Intenta nuevamente.'
    );
    httpMock.verify();
  });

  it('salesWorkspace_FormatsSaleDateInParkTimeZone', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/sales/context').flush({
      parkDate: '2026-12-07',
      windowEndDate: '2026-12-14',
      parkTimeZone: 'America/Mexico_City',
    });
    httpMock.expectOne('/api/sales/rides').flush([]);
    httpMock.expectOne('/api/sales?page=1&pageSize=10').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 20,
          ticketCount: 1,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the UTC purchase time is shown in park local time
    expect(
      (root.querySelector('[data-testid="sale-history-item"]') as HTMLElement).textContent
    ).toContain('11/12/2026 12:30');
    httpMock.verify();
  });

  it('salesWorkspace_FallsBackWhenParkTimeZoneIsInvalid', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    httpMock.expectOne('/api/sales/context').flush({
      parkDate: '2026-12-07',
      windowEndDate: '2026-12-14',
      parkTimeZone: 'Invalid/Zone',
    });
    httpMock.expectOne('/api/sales/rides').flush([]);
    httpMock.expectOne('/api/sales?page=1&pageSize=10').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 20,
          ticketCount: 1,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the listing still renders with the fallback formatting
    expect(
      (root.querySelector('[data-testid="sale-history-item"]') as HTMLElement).textContent
    ).toContain('11/12/2026 18:30');
    httpMock.verify();
  });

  it('salesWorkspace_OpensSaleDetailWithSpanishSummary', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 45.5,
          ticketCount: 2,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    (root.querySelector('[data-testid="open-sale-detail"]') as HTMLButtonElement).click();
    httpMock.expectOne('/api/sales/sale-1').flush({
      id: 'sale-1',
      employeeName: 'Grace Hopper',
      buyer: {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'DOC-1',
        email: 'ada@example.com',
        phone: '555-0100',
      },
      saleDate: '2026-12-11T18:30:00Z',
      totalAmount: 45.5,
      tickets: [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
        },
        {
          id: 'ticket-2',
          ticketCode: 'AP-20261211-BBBBBBBB',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:30:00',
          unitPrice: 22.75,
        },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const detail = root.querySelector('[data-testid="sale-detail"]') as HTMLElement;
    expect(detail).not.toBeNull();
    expect(detail.textContent).toContain('11/12/2026 18:30');
    expect(detail.textContent).toContain('Grace Hopper');
    expect(detail.textContent).toContain('Ada Lovelace');
    expect(detail.textContent).toContain('DOC-1');
    expect(detail.textContent).toContain('45.50');
    expect(detail.textContent).toContain('AP-20261211-AAAAAAAA');
    expect(detail.textContent).toContain('AP-20261211-BBBBBBBB');
    expect(detail.textContent).toContain('Carrusel');
    expect(detail.textContent).toContain('12/12/2026 10:00');
    expect(root.querySelectorAll('[data-testid="sale-detail-ticket"]').length).toBe(2);
    httpMock.verify();
  });

  it('salesWorkspace_PreviewsAndPrintsSingleVoucherWithExactQrPayload', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const portalShell = document.createElement('app-portal-shell');
    portalShell.innerHTML =
      '<header class="topbar"></header><div class="workspace"><nav></nav></div>';
    document.body.append(portalShell);
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 22.75,
          ticketCount: 1,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="open-sale-detail"]') as HTMLButtonElement).click();
    httpMock.expectOne('/api/sales/sale-1').flush({
      id: 'sale-1',
      employeeName: 'Grace Hopper',
      buyer: {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'DOC-1',
        email: 'ada@example.com',
        phone: '555-0100',
      },
      saleDate: '2026-12-11T18:30:00Z',
      totalAmount: 22.75,
      tickets: [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
        },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const printSpy = vi.spyOn(window, 'print').mockImplementation(() => undefined);
    const voucherButton = root.querySelector(
      '[data-testid="preview-voucher"]'
    ) as HTMLButtonElement;
    voucherButton.focus();

    // Act
    voucherButton.click();
    fixture.detectChanges();
    const preview = root.querySelector('[data-testid="voucher-preview"]') as HTMLElement;
    (root.querySelector('[data-testid="print-vouchers"]') as HTMLButtonElement).click();

    // Assert
    expect(preview).not.toBeNull();
    expect(preview.classList).toContain('voucher-print-root');
    expect(preview.getAttribute('role')).toBe('dialog');
    expect(preview.getAttribute('aria-modal')).toBe('true');
    expect(document.activeElement?.id).toBe('voucher-preview-title');
    expect(document.body.classList).toContain('voucher-print-active');
    expect((portalShell.querySelector('.topbar') as HTMLElement).hasAttribute('inert')).toBe(true);
    expect((portalShell.querySelector('nav') as HTMLElement).hasAttribute('inert')).toBe(true);
    expect(preview.textContent).toContain('AetheriaPark');
    expect(preview.textContent).toContain('Pase de atracción');
    expect(preview.textContent).toContain('Carrusel');
    expect(preview.textContent).toContain('Ada Lovelace');
    expect(preview.textContent).toContain('DOC-1');
    expect(preview.textContent).toContain('12/12/2026');
    expect(preview.textContent).toContain('10:00');
    expect(preview.textContent).toContain('22.75');
    expect(preview.textContent).toContain('AP-20261211-AAAAAAAA');
    const qr = preview.querySelector('[data-testid="voucher-qr"]') as SVGElement;
    expect(qr).not.toBeNull();
    expect(qr.getAttribute('data-qr-payload')).toBe('AP-20261211-AAAAAAAA');
    const qrSize = createQrMatrix('AP-20261211-AAAAAAAA').size;
    expect(qr.getAttribute('viewBox')).toBe(`-4 -4 ${qrSize + 8} ${qrSize + 8}`);
    expect((qr.querySelector('path') as SVGPathElement).getAttribute('d')).toBe(
      qrPath('AP-20261211-AAAAAAAA')
    );
    expect(printSpy).toHaveBeenCalledTimes(1);

    // Act: close the preview with Escape
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the dialog closes, the print class clears, and focus returns
    expect(root.querySelector('[data-testid="voucher-preview"]')).toBeNull();
    expect(document.body.classList).not.toContain('voucher-print-active');
    expect(document.activeElement).toBe(voucherButton);
    expect((portalShell.querySelector('nav') as HTMLElement).hasAttribute('inert')).toBe(false);

    // Act: reopen the dialog and destroy the component while it is open
    voucherButton.click();
    fixture.detectChanges();
    expect((portalShell.querySelector('.topbar') as HTMLElement).hasAttribute('inert')).toBe(true);
    fixture.destroy();

    // Assert: teardown clears modal state and portal inertness
    expect(document.body.classList).not.toContain('voucher-print-active');
    expect((portalShell.querySelector('.topbar') as HTMLElement).hasAttribute('inert')).toBe(false);
    expect((portalShell.querySelector('nav') as HTMLElement).hasAttribute('inert')).toBe(false);
    portalShell.remove();
    httpMock.verify();
  });

  it('salesWorkspace_PreviewsAndPrintsAllSaleVouchers', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 45.5,
          ticketCount: 2,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="open-sale-detail"]') as HTMLButtonElement).click();
    httpMock.expectOne('/api/sales/sale-1').flush({
      id: 'sale-1',
      employeeName: 'Grace Hopper',
      buyer: {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'DOC-1',
        email: 'ada@example.com',
        phone: '555-0100',
      },
      saleDate: '2026-12-11T18:30:00Z',
      totalAmount: 45.5,
      tickets: [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
        },
        {
          id: 'ticket-2',
          ticketCode: 'AP-20261211-BBBBBBBB',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:30:00',
          unitPrice: 22.75,
        },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const printSpy = vi.spyOn(window, 'print').mockImplementation(() => undefined);

    // Act
    (root.querySelector('[data-testid="preview-detail-vouchers"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    (root.querySelector('[data-testid="print-vouchers"]') as HTMLButtonElement).click();

    // Assert
    const qrCodes = root.querySelectorAll(
      '[data-testid="voucher-preview"] [data-testid="voucher-qr"]'
    );
    expect(qrCodes.length).toBe(2);
    expect(qrCodes[0].getAttribute('data-qr-payload')).toBe('AP-20261211-AAAAAAAA');
    expect(qrCodes[1].getAttribute('data-qr-payload')).toBe('AP-20261211-BBBBBBBB');
    expect(
      (root.querySelector('[data-testid="voucher-preview"]') as HTMLElement).textContent
    ).toContain('22.75');
    expect(printSpy).toHaveBeenCalledTimes(1);
    httpMock.verify();
  });

  it('salesWorkspace_DownloadsPngVoucherNamedAfterTicketCode', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 22.75,
          ticketCount: 1,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="open-sale-detail"]') as HTMLButtonElement).click();
    httpMock.expectOne('/api/sales/sale-1').flush({
      id: 'sale-1',
      employeeName: 'Grace Hopper',
      buyer: {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'DOC-1',
        email: 'ada@example.com',
        phone: '555-0100',
      },
      saleDate: '2026-12-11T18:30:00Z',
      totalAmount: 22.75,
      tickets: [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
        },
      ],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const drawnText: string[] = [];
    const fakeContext = {
      fillStyle: '',
      font: '',
      textAlign: 'left',
      fillRect: vi.fn(),
      fillText: vi.fn((text: string) => drawnText.push(text)),
      scale: vi.fn(),
    };
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(
      fakeContext as unknown as CanvasRenderingContext2D
    );
    vi.spyOn(HTMLCanvasElement.prototype, 'toDataURL').mockReturnValue(
      'data:image/png;base64,AAAA'
    );
    const anchors: HTMLAnchorElement[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
      this: HTMLAnchorElement
    ): void {
      anchors.push(this);
    });

    // Act
    (root.querySelector('[data-testid="preview-voucher"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    (root.querySelector('[data-testid="download-voucher"]') as HTMLButtonElement).click();

    // Assert
    expect(anchors.length).toBe(1);
    expect(anchors[0].download).toBe('boleto-AP-20261211-AAAAAAAA.png');
    expect(anchors[0].href).toBe('data:image/png;base64,AAAA');
    expect(drawnText).toContain('Carrusel');
    expect(drawnText).toContain('Ada Lovelace');
    expect(drawnText).toContain('DOC-1');
    expect(drawnText).toContain('12/12/2026');
    expect(drawnText).toContain('10:00');
    expect(drawnText).toContain('$22.75');
    expect(drawnText).toContain('AP-20261211-AAAAAAAA');
    expect(fakeContext.fillRect.mock.calls.length).toBeGreaterThan(1);
    httpMock.verify();
  });

  it('salesWorkspace_ShowsSpanishFeedbackForInaccessibleSale', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-history-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 22.75,
          ticketCount: 1,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: the sale is not accessible to the operator
    (root.querySelector('[data-testid="open-sale-detail"]') as HTMLButtonElement).click();
    httpMock.expectOne('/api/sales/sale-1').flush(
      {
        title: 'Acceso denegado',
        detail: 'No tienes acceso a esta venta.',
        status: 403,
      },
      { status: 403, statusText: 'Forbidden' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the Spanish detail is shown and no voucher controls appear
    expect(root.textContent).toContain('No tienes acceso a esta venta.');
    expect(root.querySelector('[data-testid="sale-detail"]')).toBeNull();
    expect(root.querySelector('[data-testid="preview-voucher"]')).toBeNull();

    // Act: retry from the error block
    const errorButtons = root.querySelectorAll(
      '.detail-error button'
    ) as NodeListOf<HTMLButtonElement>;
    expect(errorButtons.length).toBe(2);
    errorButtons[0].click();
    httpMock.expectOne('/api/sales/sale-1').flush(
      {
        title: 'Venta no encontrada',
        detail: 'La venta no existe o fue cancelada.',
        status: 404,
      },
      { status: 404, statusText: 'Not Found' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert: the cancellation message is shown
    expect(root.textContent).toContain('La venta no existe o fue cancelada.');
    expect(root.querySelector('[data-testid="sale-detail"]')).toBeNull();

    // Act: dismiss the error
    (root.querySelectorAll('.detail-error button')[1] as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert: the error clears
    expect(root.querySelector('.detail-error')).toBeNull();
    httpMock.verify();
  });

  it('salesWorkspace_ReschedulesFromCompletedSaleSummaryAndVoucherShowsNewTurn', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock
      .expectOne('/api/sales/rides')
      .flush([{ id: 'ride-1', name: 'Carrusel', ticketPrice: 20 }]);
    await fixture.whenStable();
    fixture.detectChanges();

    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-buyer-search', 'ada');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    httpMock.expectOne('/api/sales/buyers?search=ada').flush([
      {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-001',
        email: 'ada@example.com',
        phone: '555-0100',
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="select-sales-buyer"]') as HTMLButtonElement).click();
    const rideSelect = root.querySelector('#sales-ride') as HTMLSelectElement;
    rideSelect.value = 'ride-1';
    rideSelect.dispatchEvent(new Event('change'));
    setInputValue(root, '#sales-date', '2026-12-08');
    (root.querySelector('#load-slots') as HTMLButtonElement).click();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-08').flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 5,
        remaining: 5,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="sales-slot"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    (root.querySelector('#submit-sale') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/sales' }).flush({
      id: 'sale-1',
      buyer: {
        id: 'buyer-1',
        firstName: 'Ada',
        lastName: 'Lovelace',
        documentNumber: 'BUY-001',
        email: 'ada@example.com',
        phone: '555-0100',
      },
      saleDate: '2026-12-07T18:00:00Z',
      totalAmount: 20,
      tickets: [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261207-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-08',
          usageTime: '10:00:00',
          unitPrice: 20,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
      ],
    });
    await fixture.whenStable();
    httpMock.expectOne('/api/sales?page=1&pageSize=10').flush(emptySalesPage());
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-08').flush([
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 5,
        remaining: 4,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    (
      root.querySelector(
        '[data-testid="sale-summary"] [data-testid="reschedule-ticket"]'
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-09');
    (root.querySelector('[data-testid="load-reschedule-slots"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-09').flush([
      {
        startTime: '08:00:00',
        endTime: '08:30:00',
        capacity: 5,
        remaining: 5,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="reschedule-slot"] button') as HTMLButtonElement).click();
    const rescheduleRequest = httpMock.expectOne({
      method: 'POST',
      url: '/api/sales/sale-1/tickets/ticket-1/reschedule',
    });
    expect(rescheduleRequest.request.body).toEqual({
      usageDate: '2026-12-09',
      usageTime: '08:00:00',
    });
    rescheduleRequest.flush({
      id: 'ticket-1',
      ticketCode: 'AP-20261207-AAAAAAAA',
      rideId: 'ride-1',
      rideName: 'Carrusel',
      usageDate: '2026-12-09',
      usageTime: '08:00:00',
      unitPrice: 20,
      rescheduleCount: 1,
      checkedInAt: null,
      canReschedule: false,
      canCancel: true,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const summary = root.querySelector('[data-testid="sale-summary"]') as HTMLElement;
    expect(summary.textContent).toContain('09/12/2026');
    expect(summary.textContent).toContain('08:00');
    expect(
      (root.querySelector('[data-testid="ticket-action-success"]') as HTMLElement).textContent
    ).toContain('Ticket reprogramado.');
    (
      root.querySelector('[data-testid="preview-sale-ticket-voucher"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    const voucher = root.querySelector('[data-testid="voucher-preview"]') as HTMLElement;
    expect(voucher.textContent).toContain('09/12/2026');
    expect(voucher.textContent).toContain('08:00');
    httpMock.verify();
  });

  it('salesWorkspace_ReschedulesFromReopenedSaleDetailUsingAvailableSlots', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    await openSaleDetail(
      httpMock,
      root,
      fixture,
      [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
      ],
      22.75
    );

    // Act
    (
      root.querySelector(
        '[data-testid="sale-detail"] [data-testid="reschedule-ticket"]'
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-12');
    (root.querySelector('[data-testid="load-reschedule-slots"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-12').flush([
      {
        startTime: '08:00:00',
        endTime: '08:30:00',
        capacity: 5,
        remaining: 2,
        isPast: false,
      },
      {
        startTime: '10:00:00',
        endTime: '10:30:00',
        capacity: 5,
        remaining: 2,
        isPast: false,
      },
      {
        startTime: '11:00:00',
        endTime: '11:30:00',
        capacity: 5,
        remaining: 2,
        isPast: true,
      },
      {
        startTime: '12:00:00',
        endTime: '12:30:00',
        capacity: 5,
        remaining: 0,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    const slotRows = Array.from(
      root.querySelectorAll('[data-testid="reschedule-slot"]')
    ) as HTMLElement[];
    const rowFor = (time: string): HTMLElement =>
      slotRows.find((row) => row.textContent?.includes(time)) as HTMLElement;
    const currentRow = rowFor('10:00');
    const pastRow = rowFor('11:00');
    const fullRow = rowFor('12:00');
    expect(currentRow.textContent).toContain('Franja actual');
    expect((currentRow.querySelector('button') as HTMLButtonElement).disabled).toBe(true);
    expect(pastRow.textContent).toContain('Ya pasó');
    expect((pastRow.querySelector('button') as HTMLButtonElement).disabled).toBe(true);
    expect(fullRow.textContent).toContain('Agotado');
    expect((fullRow.querySelector('button') as HTMLButtonElement).disabled).toBe(true);

    (rowFor('08:00').querySelector('button') as HTMLButtonElement).click();
    const rescheduleRequest = httpMock.expectOne({
      method: 'POST',
      url: '/api/sales/sale-1/tickets/ticket-1/reschedule',
    });
    expect(rescheduleRequest.request.body).toEqual({
      usageDate: '2026-12-12',
      usageTime: '08:00:00',
    });
    rescheduleRequest.flush({
      id: 'ticket-1',
      ticketCode: 'AP-20261211-AAAAAAAA',
      rideId: 'ride-1',
      rideName: 'Carrusel',
      usageDate: '2026-12-12',
      usageTime: '08:00:00',
      unitPrice: 22.75,
      rescheduleCount: 1,
      checkedInAt: null,
      canReschedule: false,
      canCancel: true,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const detail = root.querySelector('[data-testid="sale-detail"]') as HTMLElement;
    expect(detail.textContent).toContain('12/12/2026 08:00');
    expect(detail.querySelector('[data-testid="reschedule-unavailable"]')).not.toBeNull();
    expect(
      (root.querySelector('[data-testid="ticket-action-success"]') as HTMLElement).textContent
    ).toContain('Ticket reprogramado.');
    httpMock.verify();
  });
  it('salesWorkspace_CancelsTicketAfterInlineConfirmationAndUpdatesTotal', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    await openSaleDetail(
      httpMock,
      root,
      fixture,
      [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
        {
          id: 'ticket-2',
          ticketCode: 'AP-20261211-BBBBBBBB',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:30:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
      ],
      45.5
    );

    // Act
    const cancelButtons = root.querySelectorAll(
      '[data-testid="sale-detail"] [data-testid="cancel-ticket"]'
    ) as NodeListOf<HTMLButtonElement>;
    cancelButtons[0].click();
    fixture.detectChanges();

    // Assert
    const confirmation = root.querySelector(
      '[data-testid="cancel-ticket-confirmation"]'
    ) as HTMLElement;
    expect(confirmation.textContent).toContain('¿Cancelar este ticket? Se liberará su lugar.');
    httpMock.expectNone({
      method: 'DELETE',
      url: '/api/sales/sale-1/tickets/ticket-1',
    });

    // Act
    (root.querySelector('[data-testid="confirm-cancel-ticket"]') as HTMLButtonElement).click();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/sales/sale-1/tickets/ticket-1' })
      .flush({ totalAmount: 22.75, saleCanceled: false });
    await fixture.whenStable();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
      items: [
        {
          id: 'sale-1',
          buyerFullName: 'Ada Lovelace',
          buyerDocumentNumber: 'DOC-1',
          saleDate: '2026-12-11T18:30:00Z',
          totalAmount: 22.75,
          ticketCount: 1,
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const detail = root.querySelector('[data-testid="sale-detail"]') as HTMLElement;
    expect(detail.textContent).toContain('22.75');
    expect(detail.textContent).not.toContain('AP-20261211-AAAAAAAA');
    expect(detail.textContent).toContain('AP-20261211-BBBBBBBB');
    expect(root.querySelectorAll('[data-testid="sale-detail-ticket"]').length).toBe(1);
    expect(root.querySelector('[data-testid="cancel-ticket-confirmation"]')).toBeNull();
    expect(
      (root.querySelector('[data-testid="ticket-action-success"]') as HTMLElement).textContent
    ).toContain('Ticket cancelado.');
    httpMock.verify();
  });
  it('salesWorkspace_CancelsFullSaleAfterConfirmationAndRefreshesHistory', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    await openSaleDetail(
      httpMock,
      root,
      fixture,
      [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
        {
          id: 'ticket-2',
          ticketCode: 'AP-20261211-BBBBBBBB',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:30:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
      ],
      45.5
    );

    // Act
    (root.querySelector('[data-testid="cancel-sale"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert
    const confirmation = root.querySelector(
      '[data-testid="cancel-sale-confirmation"]'
    ) as HTMLElement;
    expect(confirmation.textContent).toContain(
      '¿Cancelar toda la venta? Se liberarán todos los lugares.'
    );
    httpMock.expectNone({ method: 'DELETE', url: '/api/sales/sale-1' });

    // Act
    (root.querySelector('[data-testid="confirm-cancel-sale"]') as HTMLButtonElement).click();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/sales/sale-1' })
      .flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush(emptySalesPage());
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('[data-testid="sale-detail"]')).toBeNull();
    expect(root.querySelector('[data-testid="cancel-sale-confirmation"]')).toBeNull();
    expect(
      (root.querySelector('[data-testid="ticket-action-success"]') as HTMLElement).textContent
    ).toContain('Venta cancelada.');
    expect(
      (root.querySelector('[data-testid="sales-history-empty"]') as HTMLElement).textContent
    ).toContain('No se encontraron ventas con ese criterio.');
    httpMock.verify();
  });

  it('salesWorkspace_FlagsIneligibleTicketsAndShowsSpanishActionErrors', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    await openSaleDetail(
      httpMock,
      root,
      fixture,
      [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-CCCCCCCC',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
          rescheduleCount: 1,
          checkedInAt: '2026-12-11T18:30:00Z',
          canReschedule: false,
          canCancel: false,
        },
        {
          id: 'ticket-2',
          ticketCode: 'AP-20261211-DDDDDDDD',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:30:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
      ],
      45.5
    );

    const ticketRows = Array.from(
      root.querySelectorAll('[data-testid="sale-detail-ticket"]')
    ) as HTMLElement[];
    const ineligibleRow = ticketRows.find((row) =>
      row.textContent?.includes('AP-20261211-CCCCCCCC')
    ) as HTMLElement;
    const eligibleRow = ticketRows.find((row) =>
      row.textContent?.includes('AP-20261211-DDDDDDDD')
    ) as HTMLElement;

    // Assert
    expect(ineligibleRow.textContent).toContain('Reprogramación no disponible');
    expect(ineligibleRow.textContent).toContain('Cancelación no disponible');
    expect(ineligibleRow.querySelector('[data-testid="reschedule-ticket"]')).toBeNull();
    expect(ineligibleRow.querySelector('[data-testid="cancel-ticket"]')).toBeNull();
    expect(eligibleRow.querySelector('[data-testid="reschedule-ticket"]')).not.toBeNull();
    expect(eligibleRow.querySelector('[data-testid="cancel-ticket"]')).not.toBeNull();
    expect(root.querySelector('[data-testid="cancel-sale"]')).toBeNull();

    // Act
    (eligibleRow.querySelector('[data-testid="reschedule-ticket"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-13');
    (root.querySelector('[data-testid="load-reschedule-slots"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-13').flush([
      {
        startTime: '08:00:00',
        endTime: '08:30:00',
        capacity: 5,
        remaining: 1,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (root.querySelector('[data-testid="reschedule-slot"] button') as HTMLButtonElement).click();
    httpMock
      .expectOne({
        method: 'POST',
        url: '/api/sales/sale-1/tickets/ticket-2/reschedule',
      })
      .flush(
        {
          title: 'Franja no disponible',
          detail: 'La franja seleccionada ya no tiene capacidad disponible.',
          status: 409,
        },
        { status: 409, statusText: 'Conflict' }
      );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(
      (root.querySelector('[data-testid="ticket-action-error"]') as HTMLElement).textContent
    ).toContain('La franja seleccionada ya no tiene capacidad disponible.');
    expect(root.querySelector('[data-testid="reschedule-editor"]')).not.toBeNull();
    httpMock.verify();
  });

  it('salesWorkspace_ReschedulesDateOutsideWindowWithoutRequest', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    await openSaleDetail(
      httpMock,
      root,
      fixture,
      [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
      ],
      22.75
    );

    // Act
    (
      root.querySelector(
        '[data-testid="sale-detail"] [data-testid="reschedule-ticket"]'
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-20');
    (root.querySelector('[data-testid="load-reschedule-slots"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    // Assert
    expect(root.textContent).toContain('La fecha debe estar dentro de los próximos 7 días.');
    httpMock.expectNone({
      method: 'GET',
      url: '/api/sales/rides/ride-1/slots?date=2026-12-20',
    });

    // Act: a stale slot response is discarded after the date changes
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-13');
    (root.querySelector('[data-testid="load-reschedule-slots"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-14');
    fixture.detectChanges();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-13').flush([
      {
        startTime: '08:00:00',
        endTime: '08:30:00',
        capacity: 5,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelectorAll('[data-testid="reschedule-slot"]').length).toBe(0);

    // Act: loading the new date shows slots, then changing it clears them
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-13');
    (root.querySelector('[data-testid="load-reschedule-slots"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    httpMock.expectOne('/api/sales/rides/ride-1/slots?date=2026-12-13').flush([
      {
        startTime: '08:00:00',
        endTime: '08:30:00',
        capacity: 5,
        remaining: 2,
        isPast: false,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelectorAll('[data-testid="reschedule-slot"]').length).toBe(1);
    setInputValue(root, '[data-testid="reschedule-date"]', '2026-12-14');
    fixture.detectChanges();

    // Assert
    expect(root.querySelectorAll('[data-testid="reschedule-slot"]').length).toBe(0);
    httpMock.verify();
  });

  it('salesWorkspace_CancelsLastTicketAndClosesSale', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;
    flushContext(httpMock);
    httpMock.expectOne('/api/sales/rides').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    await openSaleDetail(
      httpMock,
      root,
      fixture,
      [
        {
          id: 'ticket-1',
          ticketCode: 'AP-20261211-AAAAAAAA',
          rideId: 'ride-1',
          rideName: 'Carrusel',
          usageDate: '2026-12-12',
          usageTime: '10:00:00',
          unitPrice: 22.75,
          rescheduleCount: 0,
          checkedInAt: null,
          canReschedule: true,
          canCancel: true,
        },
      ],
      22.75
    );

    // Act: cancel fails with the Spanish problem detail
    (
      root.querySelector(
        '[data-testid="sale-detail"] [data-testid="cancel-ticket"]'
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    (root.querySelector('[data-testid="confirm-cancel-ticket"]') as HTMLButtonElement).click();
    httpMock.expectOne({ method: 'DELETE', url: '/api/sales/sale-1/tickets/ticket-1' }).flush(
      {
        title: 'Acción no permitida',
        detail: 'El ticket ya fue utilizado y no puede cancelarse.',
        status: 409,
      },
      { status: 409, statusText: 'Conflict' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(
      (root.querySelector('[data-testid="ticket-action-error"]') as HTMLElement).textContent
    ).toContain('El ticket ya fue utilizado y no puede cancelarse.');
    expect(root.querySelector('[data-testid="cancel-ticket-confirmation"]')).not.toBeNull();

    // Act: retrying succeeds and auto-cancels the sale
    (root.querySelector('[data-testid="confirm-cancel-ticket"]') as HTMLButtonElement).click();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/sales/sale-1/tickets/ticket-1' })
      .flush({ totalAmount: 0, saleCanceled: true });
    await fixture.whenStable();
    httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush(emptySalesPage());
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(root.querySelector('[data-testid="sale-detail"]')).toBeNull();
    expect(
      (root.querySelector('[data-testid="ticket-action-success"]') as HTMLElement).textContent
    ).toContain('Ticket cancelado. La venta quedó cancelada.');
    httpMock.verify();
  });
});

async function openSaleDetail(
  httpMock: HttpTestingController,
  root: HTMLElement,
  fixture: ComponentFixture<SalesWorkspace>,
  tickets: SaleTicketSummary[],
  totalAmount: number
): Promise<void> {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  setInputValue(root, '#sales-history-search', 'ada');
  await vi.advanceTimersByTimeAsync(300);
  vi.useRealTimers();
  httpMock.expectOne('/api/sales?page=1&pageSize=10&search=ada').flush({
    items: [
      {
        id: 'sale-1',
        buyerFullName: 'Ada Lovelace',
        buyerDocumentNumber: 'DOC-1',
        saleDate: '2026-12-11T18:30:00Z',
        totalAmount,
        ticketCount: tickets.length,
      },
    ],
    page: 1,
    pageSize: 10,
    totalCount: 1,
    totalPages: 1,
  });
  await fixture.whenStable();
  fixture.detectChanges();
  (root.querySelector('[data-testid="open-sale-detail"]') as HTMLButtonElement).click();
  httpMock.expectOne('/api/sales/sale-1').flush({
    id: 'sale-1',
    employeeName: 'Grace Hopper',
    buyer: {
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'DOC-1',
      email: 'ada@example.com',
      phone: '555-0100',
    },
    saleDate: '2026-12-11T18:30:00Z',
    totalAmount,
    tickets,
  });
  await fixture.whenStable();
  fixture.detectChanges();
}

function flushContext(httpMock: HttpTestingController): void {
  httpMock.expectOne('/api/sales/context').flush({
    parkDate: '2026-12-07',
    windowEndDate: '2026-12-14',
    parkTimeZone: 'UTC',
  });
  httpMock.expectOne('/api/sales?page=1&pageSize=10').flush(emptySalesPage());
}

function emptySalesPage() {
  return {
    items: [],
    page: 1,
    pageSize: 10,
    totalCount: 0,
    totalPages: 0,
  };
}

function qrPath(ticketCode: string): string {
  const matrix = createQrMatrix(ticketCode);
  let path = '';
  for (let row = 0; row < matrix.size; row++) {
    for (let column = 0; column < matrix.size; column++) {
      if (matrix.isDark(row, column)) {
        path += `M${column} ${row}h1v1h-1z`;
      }
    }
  }
  return path;
}

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
