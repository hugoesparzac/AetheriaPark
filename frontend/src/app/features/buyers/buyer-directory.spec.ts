import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { paged } from '../../shared/pagination/paged-result.spec-helper';
import { afterEach, vi } from 'vitest';
import { BuyerDirectory } from './buyer-directory';

describe('BuyerDirectory', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('buyerDirectory_RegistersBuyer_AndDisplaysDirectory', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    setInputValue(fixture.nativeElement, '#buyer-first-name', '  Ada  ');
    setInputValue(fixture.nativeElement, '#buyer-last-name', '  Lovelace  ');
    setInputValue(fixture.nativeElement, '#buyer-document', '  BUY-001  ');
    setInputValue(fixture.nativeElement, '#buyer-email', '  ADA@EXAMPLE.COM  ');
    setInputValue(fixture.nativeElement, '#buyer-phone', '  555-0100  ');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const createRequest = httpMock.expectOne({ method: 'POST', url: '/api/buyers' });
    const payload = createRequest.request.body as {
      firstName: string;
      lastName: string;
      documentNumber: string;
      email: string | null;
      phone: string | null;
    };
    createRequest.flush({
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-001',
      email: 'ada@example.com',
      phone: '555-0100',
    });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(payload).toEqual({
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-001',
      email: 'ADA@EXAMPLE.COM',
      phone: '555-0100',
    });
    const row = fixture.nativeElement.querySelector('[data-testid="buyer-row"]') as HTMLElement;
    expect(row.textContent).toContain('Ada Lovelace');
    expect(row.textContent).toContain('BUY-001');
    expect(row.textContent).toContain('ada@example.com');
    expect(row.textContent).toContain('555-0100');
    httpMock.verify();
  });

  it('buyerDirectory_ShowsSpanishEmptyState_WhenNoBuyersRegistered', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    // Act
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const text = fixture.nativeElement.textContent as string;
    expect(text).not.toContain('Cargando compradores…');
    expect(text).toContain('No hay compradores registrados.');
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]');
    expect(rows.length).toBe(0);
    httpMock.verify();
  });

  it('buyerDirectory_SearchesBuyers_AndShowsNoMatchesEmptyState', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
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
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    scheduleSearch(fixture.nativeElement, '  ada  ');
    await waitForSearchDebounce();
    const searchRequest = httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=ada');
    searchRequest.flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const matchingRows = fixture.nativeElement.querySelectorAll(
      '[data-testid="buyer-row"]'
    ) as NodeListOf<HTMLElement>;

    scheduleSearch(fixture.nativeElement, 'zzz');
    await waitForSearchDebounce();
    httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=zzz').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    const emptyText = fixture.nativeElement.textContent as string;
    const emptyRows = fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]');

    // Assert
    expect(matchingRows.length).toBe(1);
    expect(matchingRows[0].textContent).toContain('Ada Lovelace');
    expect(emptyRows.length).toBe(0);
    expect(emptyText).toContain('No se encontraron compradores con ese criterio.');
    httpMock.verify();
  });

  it('buyerDirectory_RejectsInvalidForm_WithSpanishMessages_WithoutSubmitting', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const emptySubmitText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#buyer-first-name', 'a'.repeat(101));
    setInputValue(fixture.nativeElement, '#buyer-last-name', 'b'.repeat(101));
    setInputValue(fixture.nativeElement, '#buyer-document', 'c'.repeat(31));
    setInputValue(fixture.nativeElement, '#buyer-email', 'correo-invalido');
    setInputValue(fixture.nativeElement, '#buyer-phone', '1'.repeat(31));
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const invalidSubmitText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#buyer-first-name', 'Ada');
    setInputValue(fixture.nativeElement, '#buyer-last-name', 'Lovelace');
    setInputValue(fixture.nativeElement, '#buyer-document', 'BUY-001');
    setInputValue(fixture.nativeElement, '#buyer-phone', '555-0100');
    setInputValue(fixture.nativeElement, '#buyer-email', 'ada@example.com.');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const trailingDotEmailText = fixture.nativeElement.textContent as string;

    setInputValue(fixture.nativeElement, '#buyer-email', 'ada@[127.0.0.1]');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const bracketHostEmailText = fixture.nativeElement.textContent as string;

    // Assert
    expect(emptySubmitText).toContain('Ingresa el nombre del comprador.');
    expect(emptySubmitText).toContain('Ingresa el apellido del comprador.');
    expect(emptySubmitText).toContain('Ingresa el número de documento.');
    expect(invalidSubmitText).toContain('El nombre no debe superar 100 caracteres.');
    expect(invalidSubmitText).toContain('El apellido no debe superar 100 caracteres.');
    expect(invalidSubmitText).toContain('El documento no debe superar 30 caracteres.');
    expect(invalidSubmitText).toContain('Ingresa un correo electrónico válido.');
    expect(invalidSubmitText).toContain('El teléfono no debe superar 30 caracteres.');
    expect(trailingDotEmailText).toContain('Ingresa un correo electrónico válido.');
    expect(bracketHostEmailText).toContain('Ingresa un correo electrónico válido.');
    httpMock.expectNone({ method: 'POST', url: '/api/buyers' });
    httpMock.verify();
  });

  it('buyerDirectory_FocusesFirstInvalidControl_AndAnnouncesSummary', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const activeElement = document.activeElement as HTMLElement | null;
    expect(activeElement?.id).toBe('buyer-first-name');
    expect(fixture.nativeElement.textContent).toContain(
      'Revisa los campos marcados en el formulario.'
    );
    httpMock.verify();
  });

  it('buyerDirectory_FocusesFormOnEditAndCancel', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-buyer"]'
    ) as HTMLButtonElement;

    // Act
    editButton.click();
    fixture.detectChanges();
    const focusedOnEdit = document.activeElement as HTMLElement | null;
    const cancelButton = fixture.nativeElement.querySelector(
      'form button.secondary'
    ) as HTMLButtonElement;
    cancelButton.click();
    fixture.detectChanges();
    const focusedOnCancel = document.activeElement as HTMLElement | null;

    // Assert
    expect(focusedOnEdit?.id).toBe('buyer-first-name');
    expect(focusedOnCancel?.id).toBe('buyer-form-title');
    httpMock.verify();
  });

  it('buyerDirectory_ShowsServerFeedback_ForDuplicateDocumentConflict', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    fillValidBuyerForm(fixture.nativeElement);
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/buyers' }).flush(
      {
        title: 'Documento duplicado',
        detail: 'Ya existe un comprador con ese número de documento.',
      },
      { status: 409, statusText: 'Conflict' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('Ya existe un comprador con ese número de documento.');
    httpMock.expectNone('/api/buyers');
    httpMock.verify();
  });

  it('buyerDirectory_ClearsStaleListError_AfterSuccessfulRetry', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock
      .expectOne('/api/buyers?page=1&pageSize=10')
      .flush({ title: 'Error' }, { status: 500, statusText: 'Internal Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();
    const initialText = fixture.nativeElement.textContent as string;

    // Act
    scheduleSearch(fixture.nativeElement, 'ada');
    await waitForSearchDebounce();
    httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=ada').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(initialText).toContain('No se pudieron cargar los compradores. Intenta nuevamente.');
    expect(initialText).not.toContain('No hay compradores registrados.');
    const alert = fixture.nativeElement.querySelector('[role="alert"]');
    expect(alert).toBeNull();
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]');
    expect(rows.length).toBe(1);
    httpMock.verify();
  });

  it('buyerDirectory_UsesNeutralFallback_ForConflictWithoutDetail', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    fillValidBuyerForm(fixture.nativeElement);
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'POST', url: '/api/buyers' })
      .flush({ title: 'Conflicto' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain(
      'No se pudo guardar el comprador por un conflicto de datos.'
    );
    httpMock.verify();
  });

  it('buyerDirectory_ResetsSearchAndReloadsDirectory_AfterCreate', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    scheduleSearch(fixture.nativeElement, 'zzz');
    await waitForSearchDebounce();
    httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=zzz').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    fillValidBuyerForm(fixture.nativeElement);
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/buyers' }).flush({
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-001',
      email: 'ada@example.com',
      phone: '555-0100',
    });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const searchInput = fixture.nativeElement.querySelector('#buyer-search') as HTMLInputElement;
    expect(searchInput.value).toBe('');
    const row = fixture.nativeElement.querySelector('[data-testid="buyer-row"]') as HTMLElement;
    expect(row.textContent).toContain('Ada Lovelace');
    httpMock.expectNone('/api/buyers?page=1&pageSize=10&search=zzz');
    httpMock.verify();
  });

  it('buyerDirectory_SubmitsBlankOptionals_AndShowsSuccess', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#buyer-first-name', 'Ada');
    setInputValue(fixture.nativeElement, '#buyer-last-name', 'Lovelace');
    setInputValue(fixture.nativeElement, '#buyer-document', 'BUY-001');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const createRequest = httpMock.expectOne({ method: 'POST', url: '/api/buyers' });
    const payload = createRequest.request.body as {
      email: string | null;
      phone: string | null;
    };
    createRequest.flush({
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-001',
      email: null,
      phone: null,
    });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: null,
          phone: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(payload.email).toBeNull();
    expect(payload.phone).toBeNull();
    const status = fixture.nativeElement.querySelector('[role="status"]') as HTMLElement;
    expect(status.textContent).toContain('Comprador registrado.');
    httpMock.verify();
  });

  it('buyerDirectory_KeepsLatestSearchResult_WhenResponsesArriveOutOfOrder', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    scheduleSearch(fixture.nativeElement, 'a');
    await waitForSearchDebounce();
    const firstRequest = httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=a');
    scheduleSearch(fixture.nativeElement, 'ab');
    await waitForSearchDebounce();
    const secondRequest = httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=ab');

    // Act
    secondRequest.flush(
      paged([
        {
          id: 'buyer-2',
          firstName: 'Grace',
          lastName: 'Hopper',
          documentNumber: 'BUY-002',
          email: null,
          phone: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    firstRequest.flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: null,
          phone: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const row = fixture.nativeElement.querySelector('[data-testid="buyer-row"]') as HTMLElement;
    expect(row.textContent).toContain('Grace Hopper');
    expect(row.textContent).not.toContain('Ada Lovelace');
    httpMock.verify();
  });

  it('buyerDirectory_CancelsEdit_WithoutSubmitting', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-buyer"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    setInputValue(fixture.nativeElement, '#buyer-first-name', 'Grace');

    // Act
    const cancelButton = fixture.nativeElement.querySelector(
      'form button.secondary'
    ) as HTMLButtonElement;
    cancelButton.click();
    fixture.detectChanges();

    // Assert
    const title = fixture.nativeElement.querySelector('.form-title') as HTMLElement;
    const firstNameInput = fixture.nativeElement.querySelector(
      '#buyer-first-name'
    ) as HTMLInputElement;
    expect(title.textContent).toContain('Registrar comprador');
    expect(firstNameInput.value).toBe('');
    httpMock.expectNone({ method: 'PUT', url: '/api/buyers/buyer-1' });
    httpMock.verify();
  });

  it('buyerDirectory_SkipsDelete_WhenConfirmationIsCancelled', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: null,
          phone: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-buyer"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar al comprador "Ada Lovelace"?');
    httpMock.expectNone({ method: 'DELETE', url: '/api/buyers/buyer-1' });
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]');
    expect(rows.length).toBe(1);
    httpMock.verify();
  });

  it('buyerDirectory_ShowsBackendValidationErrors', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    fillValidBuyerForm(fixture.nativeElement);
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/buyers' }).flush(
      {
        title: 'Datos inválidos',
        errors: { Email: ['El correo electrónico no es válido.'] },
      },
      { status: 400, statusText: 'Bad Request' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('El correo electrónico no es válido.');
    httpMock.verify();
  });

  it('buyerDirectory_ReloadsAndClearsEdit_WhenUpdateReturns404', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: null,
          phone: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-buyer"]'
    ) as HTMLButtonElement;
    editButton.click();
    fixture.detectChanges();
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'PUT', url: '/api/buyers/buyer-1' })
      .flush({ detail: 'El comprador no existe.' }, { status: 404, statusText: 'Not Found' });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('El comprador no existe.');
    const title = fixture.nativeElement.querySelector('.form-title') as HTMLElement;
    expect(title.textContent).toContain('Registrar comprador');
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]');
    expect(rows.length).toBe(0);
    httpMock.verify();
  });

  it('buyerDirectory_DebouncesRapidSearchInput', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    scheduleSearch(fixture.nativeElement, 'a');
    scheduleSearch(fixture.nativeElement, 'ab');
    await waitForSearchDebounce();
    const request = httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=ab');
    request.flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    httpMock.expectNone('/api/buyers?page=1&pageSize=10&search=a');
    httpMock.verify();
  });

  it('buyerDirectory_KeepsRowsVisible_WhileSearching', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: null,
          phone: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    scheduleSearch(fixture.nativeElement, 'ada');
    await waitForSearchDebounce();
    const request = httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=ada');
    fixture.detectChanges();
    const region = fixture.nativeElement.querySelector('.table-scroll') as HTMLElement;
    const busyDuringSearch = region.getAttribute('aria-busy');
    const rowsDuringSearch = fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]');
    request.flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    const busyAfterSearch = region.getAttribute('aria-busy');

    // Assert
    expect(busyDuringSearch).toBe('true');
    expect(rowsDuringSearch.length).toBe(1);
    expect(busyAfterSearch).toBe('false');
    httpMock.verify();
  });

  it('buyerDirectory_ReopensSearch_AfterCreateReset', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    scheduleSearch(fixture.nativeElement, 'zzz');
    await waitForSearchDebounce();
    httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=zzz').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    fillValidBuyerForm(fixture.nativeElement);
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock.expectOne({ method: 'POST', url: '/api/buyers' }).flush({
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-001',
      email: 'ada@example.com',
      phone: '555-0100',
    });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Act
    scheduleSearch(fixture.nativeElement, 'zzz');
    await waitForSearchDebounce();
    const repeatedSearch = httpMock.expectOne('/api/buyers?page=1&pageSize=10&search=zzz');
    repeatedSearch.flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const searchInput = fixture.nativeElement.querySelector('#buyer-search') as HTMLInputElement;
    expect(searchInput.value).toBe('zzz');
    httpMock.verify();
  });

  it('buyerDirectory_PaginatesDirectory_AndChangesPageSize', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const firstPage = Array.from({ length: 10 }, (_, index) => ({
      id: `buyer-${index}`,
      firstName: `Buyer${index}`,
      lastName: 'Page',
      documentNumber: `BUY-PAGE-${index}`,
      email: null,
      phone: null,
    }));
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged(firstPage, 1, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();

    // Act: next page
    const next = Array.from(fixture.nativeElement.querySelectorAll('.pagination button')).find(
      (button) => (button as HTMLElement).textContent?.includes('Siguiente')
    ) as HTMLButtonElement;
    next.click();
    await fixture.whenStable();
    httpMock.expectOne('/api/buyers?page=2&pageSize=10').flush(paged(firstPage, 2, 10, 25));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Mostrando 11–20 de 25');
    expect(fixture.nativeElement.textContent).toContain('Página 2 de 3');

    // Act: change page size
    const select = fixture.nativeElement.querySelector('.pagination select') as HTMLSelectElement;
    select.value = '30';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    httpMock.expectOne('/api/buyers?page=1&pageSize=30').flush(paged(firstPage, 1, 30, 25));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(fixture.nativeElement.querySelector('.pagination')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Mostrando 1–25 de 25');
    expect(fixture.nativeElement.textContent).toContain('Página 1 de 1');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]').length).toBe(10);
    httpMock.verify();
  });

  it('buyerDirectory_clampsToLastPage_afterDeletingTheOnlyRowOnTheLastPage', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const firstPage = Array.from({ length: 10 }, (_, index) => ({
      id: `buyer-${index}`,
      firstName: `Buyer${index}`,
      lastName: 'Page',
      documentNumber: `BUY-PAGE-${index}`,
      email: null,
      phone: null,
    }));
    const lastBuyer = {
      id: 'buyer-last',
      firstName: 'Last',
      lastName: 'Buyer',
      documentNumber: 'BUY-LAST',
      email: null,
      phone: null,
    };
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged(firstPage, 1, 10, 11));
    await fixture.whenStable();
    fixture.detectChanges();
    const next = Array.from(fixture.nativeElement.querySelectorAll('.pagination button')).find(
      (button) => (button as HTMLElement).textContent?.includes('Siguiente')
    ) as HTMLButtonElement;
    next.click();
    await fixture.whenStable();
    httpMock.expectOne('/api/buyers?page=2&pageSize=10').flush(paged([lastBuyer], 2, 10, 11));
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-buyer"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/buyers/buyer-last' })
      .flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();
    httpMock.expectOne('/api/buyers?page=2&pageSize=10').flush(paged([], 2, 10, 10));
    await fixture.whenStable();
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged(firstPage, 1, 10, 10));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Buyer0 Page');
    expect(text).not.toContain('No hay compradores registrados.');
    expect(fixture.nativeElement.querySelector('.pagination')).toBeNull();
    expect(confirmSpy).toHaveBeenCalled();
    httpMock.verify();
  });

  it('buyerDirectory_ClearsStaleConflict_WhenSubmittingInvalidForm', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    fillValidBuyerForm(fixture.nativeElement);
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'POST', url: '/api/buyers' })
      .flush(
        { detail: 'Ya existe un comprador con ese número de documento.' },
        { status: 409, statusText: 'Conflict' }
      );
    await fixture.whenStable();
    fixture.detectChanges();
    const staleError = document.querySelector('[role="alert"]') as HTMLElement;
    expect(staleError.textContent).toContain('Ya existe un comprador');

    // Act
    setInputValue(fixture.nativeElement, '#buyer-first-name', '');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = document.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('Revisa los campos marcados en el formulario.');
    expect(alert.textContent).not.toContain('Ya existe un comprador');
    httpMock.expectNone({ method: 'POST', url: '/api/buyers' });
    httpMock.verify();
  });

  it('buyerDirectory_CancelsPendingSearch_WhenSaving', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();
    scheduleSearch(fixture.nativeElement, 'zzz');
    fillValidBuyerForm(fixture.nativeElement);
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    httpMock.expectOne({ method: 'POST', url: '/api/buyers' }).flush({
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Lovelace',
      documentNumber: 'BUY-001',
      email: 'ada@example.com',
      phone: '555-0100',
    });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    fixture.detectChanges();
    await waitForSearchDebounce();

    // Assert
    httpMock.expectNone('/api/buyers?page=1&pageSize=10&search=zzz');
    httpMock.verify();
  });

  it('buyerDirectory_EditsBuyer_AndUpdatesDirectory', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const editButton = fixture.nativeElement.querySelector(
      '[data-testid="edit-buyer"]'
    ) as HTMLButtonElement;

    // Act
    editButton.click();
    fixture.detectChanges();
    const titleText = (fixture.nativeElement.querySelector('.form-title') as HTMLElement)
      .textContent as string;
    const firstNameInput = fixture.nativeElement.querySelector(
      '#buyer-first-name'
    ) as HTMLInputElement;
    const prefilledFirstName = firstNameInput.value;
    setInputValue(fixture.nativeElement, '#buyer-last-name', '  Byron  ');
    setInputValue(fixture.nativeElement, '#buyer-document', '  BUY-009  ');
    setInputValue(fixture.nativeElement, '#buyer-email', '  ada.byron@example.com  ');
    setInputValue(fixture.nativeElement, '#buyer-phone', '');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    const updateRequest = httpMock.expectOne({
      method: 'PUT',
      url: '/api/buyers/buyer-1',
    });
    const payload = updateRequest.request.body as {
      firstName: string;
      lastName: string;
      documentNumber: string;
      email: string | null;
      phone: string | null;
    };
    updateRequest.flush({
      id: 'buyer-1',
      firstName: 'Ada',
      lastName: 'Byron',
      documentNumber: 'BUY-009',
      email: 'ada.byron@example.com',
      phone: null,
    });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Byron',
          documentNumber: 'BUY-009',
          email: 'ada.byron@example.com',
          phone: null,
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(titleText).toContain('Editar comprador: Ada Lovelace');
    expect(prefilledFirstName).toBe('Ada');
    expect(payload).toEqual({
      firstName: 'Ada',
      lastName: 'Byron',
      documentNumber: 'BUY-009',
      email: 'ada.byron@example.com',
      phone: null,
    });
    const row = fixture.nativeElement.querySelector('[data-testid="buyer-row"]') as HTMLElement;
    expect(row.textContent).toContain('Ada Byron');
    expect(row.textContent).toContain('BUY-009');
    expect(row.textContent).toContain('ada.byron@example.com');
    expect(row.textContent).toContain('—');
    const resetTitle = fixture.nativeElement.querySelector('.form-title') as HTMLElement;
    expect(resetTitle.textContent).toContain('Registrar comprador');
    httpMock.verify();
  });

  it('buyerDirectory_ConfirmsRemoval_AndRemovesFromDirectory', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(
      paged([
        {
          id: 'buyer-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          documentNumber: 'BUY-001',
          email: 'ada@example.com',
          phone: '555-0100',
        },
      ])
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const deleteButton = fixture.nativeElement.querySelector(
      '[data-testid="delete-buyer"]'
    ) as HTMLButtonElement;

    // Act
    deleteButton.click();
    await fixture.whenStable();
    httpMock
      .expectOne({ method: 'DELETE', url: '/api/buyers/buyer-1' })
      .flush(null, { status: 204, statusText: 'No Content' });
    httpMock.expectOne('/api/buyers?page=1&pageSize=10').flush(paged([]));
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    expect(confirmSpy).toHaveBeenCalledWith('¿Eliminar al comprador "Ada Lovelace"?');
    const activeElement = document.activeElement as HTMLElement | null;
    expect(activeElement?.id).toBe('buyer-directory-title');
    const rows = fixture.nativeElement.querySelectorAll('[data-testid="buyer-row"]');
    expect(rows.length).toBe(0);
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('No hay compradores registrados.');
    httpMock.verify();
  });
});

function fillValidBuyerForm(root: HTMLElement): void {
  setInputValue(root, '#buyer-first-name', 'Ada');
  setInputValue(root, '#buyer-last-name', 'Lovelace');
  setInputValue(root, '#buyer-document', 'BUY-001');
  setInputValue(root, '#buyer-email', 'ada@example.com');
  setInputValue(root, '#buyer-phone', '555-0100');
}

function scheduleSearch(root: HTMLElement, value: string): void {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  setInputValue(root, '#buyer-search', value);
}

async function waitForSearchDebounce(): Promise<void> {
  await vi.advanceTimersByTimeAsync(300);
  vi.useRealTimers();
}

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
