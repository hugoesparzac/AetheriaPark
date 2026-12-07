import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, vi } from 'vitest';
import { SalesWorkspace } from './sales-workspace';

describe('SalesWorkspace', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('salesWorkspace_SearchesAndQuickRegistersBuyerWithSpanishValidation', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [SalesWorkspace],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SalesWorkspace);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    const root = fixture.nativeElement as HTMLElement;

    // Act: search and select an existing buyer
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    setInputValue(root, '#sales-buyer-search', '  ada  ');
    await vi.advanceTimersByTimeAsync(300);
    vi.useRealTimers();
    const searchRequest = httpMock.expectOne('/api/sales/buyers?search=ada');
    searchRequest.flush([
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
    const option = root.querySelector('[data-testid="sales-buyer-option"]') as HTMLElement;
    const selectButton = root.querySelector(
      '[data-testid="select-sales-buyer"]'
    ) as HTMLButtonElement;
    selectButton.click();
    fixture.detectChanges();
    const selectedAfterSearch = (
      root.querySelector('[data-testid="selected-buyer"]') as HTMLElement
    ).textContent;

    // Act: submit empty quick-registration form
    const form = root.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const emptySubmitText = root.textContent as string;

    // Act: submit overly long name
    setInputValue(root, '#sales-buyer-first-name', 'a'.repeat(101));
    setInputValue(root, '#sales-buyer-last-name', 'Hopper');
    setInputValue(root, '#sales-buyer-document', 'BUY-REAL-001');
    setInputValue(root, '#sales-buyer-email', 'grace@example.com');
    setInputValue(root, '#sales-buyer-phone', '555-0200');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const longNameText = root.textContent as string;

    // Act: submit malformed email
    setInputValue(root, '#sales-buyer-first-name', 'Grace');
    setInputValue(root, '#sales-buyer-email', 'correo-invalido');
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const malformedEmailText = root.textContent as string;

    // Act: submit valid quick registration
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

    // Assert
    expect(option.textContent).toContain('Ada Lovelace');
    expect(option.textContent).toContain('BUY-001');
    expect(selectedAfterSearch).toContain('Ada Lovelace');
    expect(emptySubmitText).toContain('Ingresa el nombre del comprador.');
    expect(emptySubmitText).toContain('Ingresa el apellido del comprador.');
    expect(emptySubmitText).toContain('Ingresa el número de documento.');
    expect(longNameText).toContain('El nombre no debe superar 100 caracteres.');
    expect(malformedEmailText).toContain('Ingresa un correo electrónico válido.');
    expect(payload).toEqual({
      firstName: 'Grace',
      lastName: 'Hopper',
      documentNumber: 'BUY-REAL-001',
      email: 'grace@example.com',
      phone: '555-0200',
    });
    const selectedBuyer = root.querySelector('[data-testid="selected-buyer"]') as HTMLElement;
    expect(selectedBuyer.textContent).toContain('Grace Hopper');
    expect(root.textContent).toContain('Comprador registrado.');
    httpMock.expectNone({ method: 'POST', url: '/api/sales/buyers' });
    httpMock.verify();
  });
});

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
