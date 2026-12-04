import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BuyerDirectory } from './buyer-directory';

describe('BuyerDirectory', () => {
  it('buyerDirectory_RegistersBuyer_AndDisplaysDirectory', async () => {
    // Arrange
    TestBed.configureTestingModule({
      imports: [BuyerDirectory],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(BuyerDirectory);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    httpMock.expectOne('/api/buyers').flush([]);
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
    httpMock.expectOne('/api/buyers').flush([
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
    httpMock.expectOne('/api/buyers').flush([]);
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
});

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}
