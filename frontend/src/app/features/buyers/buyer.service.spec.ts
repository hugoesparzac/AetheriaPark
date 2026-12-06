import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Buyer, BuyerService } from './buyer.service';

describe('BuyerService', () => {
  it('buyerService_listsBuyersWithOptionalSearchQuery', () => {
    // Arrange
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const service = TestBed.inject(BuyerService);
    const httpMock = TestBed.inject(HttpTestingController);
    const buyers: Buyer[] = [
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
    ];
    let allBuyers: Buyer[] | undefined;
    let matchingBuyers: Buyer[] | undefined;

    // Act
    service.list().subscribe((result) => (allBuyers = result));
    const allRequest = httpMock.expectOne('/api/buyers');
    allRequest.flush(buyers);
    service.list('  ada  ').subscribe((result) => (matchingBuyers = result));
    const searchRequest = httpMock.expectOne('/api/buyers?search=ada');
    searchRequest.flush([buyers[0]]);

    // Assert
    expect(allBuyers).toEqual(buyers);
    expect(matchingBuyers).toEqual([buyers[0]]);
    httpMock.verify();
  });
});
