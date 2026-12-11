import { afterEach, vi } from 'vitest';
import { Voucher } from './voucher';
import { downloadVoucherPng } from './voucher-png';

describe('downloadVoucherPng', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('voucherPng_TruncatesLongTextAndNamesFileWithTicketCode', () => {
    // Arrange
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
    const voucher: Voucher = {
      ticketCode: 'AP-20261211-AAAAAAAA',
      rideName: 'R'.repeat(40),
      buyerName: 'B'.repeat(50),
      buyerDocumentNumber: 'D'.repeat(40),
      usageDate: '2026-12-12',
      usageTime: '10:00:00',
      unitPrice: 22.75,
    };

    // Act
    downloadVoucherPng(voucher);

    // Assert
    const ride = drawnText.find((text) => text.startsWith('RRR')) ?? '';
    const buyer = drawnText.find((text) => text.startsWith('BBB')) ?? '';
    const document = drawnText.find((text) => text.startsWith('DDD')) ?? '';
    expect(ride.length).toBe(28);
    expect(ride.endsWith('…')).toBe(true);
    expect(buyer.length).toBe(32);
    expect(buyer.endsWith('…')).toBe(true);
    expect(document.length).toBe(30);
    expect(document.endsWith('…')).toBe(true);
    expect(anchors.length).toBe(1);
    expect(anchors[0].download).toBe('boleto-AP-20261211-AAAAAAAA.png');
    expect(anchors[0].isConnected).toBe(false);
  });
});
