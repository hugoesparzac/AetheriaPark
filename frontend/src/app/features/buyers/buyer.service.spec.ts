import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PagedResult } from '../../shared/pagination/paged-result';
import { paged } from '../../shared/pagination/paged-result.spec-helper';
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
    let allBuyers: PagedResult<Buyer> | undefined;
    let matchingBuyers: PagedResult<Buyer> | undefined;

    // Act
    service.list(undefined, 1, 10).subscribe((result) => (allBuyers = result));
    const allRequest = httpMock.expectOne('/api/buyers?page=1&pageSize=10');
    allRequest.flush(paged(buyers));
    service.list('  ada  ', 2, 30).subscribe((result) => (matchingBuyers = result));
    const searchRequest = httpMock.expectOne('/api/buyers?page=2&pageSize=30&search=ada');
    searchRequest.flush(paged([buyers[0]], 2, 30));

    // Assert
    expect(allBuyers?.items).toEqual(buyers);
    expect(matchingBuyers?.items).toEqual([buyers[0]]);
    httpMock.verify();
  });
});
