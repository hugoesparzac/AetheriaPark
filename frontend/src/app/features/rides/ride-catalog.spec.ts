import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RideCatalog } from './ride-catalog';

describe('RideCatalog', () => {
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
});