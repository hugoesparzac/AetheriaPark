import { createQrMatrix } from './qr-code';

describe('createQrMatrix', () => {
  it('qrCode_EncodesExactTicketCode', () => {
    // Arrange
    const ticketCode = 'AP-20261211-AAAAAAAA';
    const otherCode = 'AP-20261211-BBBBBBBB';

    // Act
    const matrix = createQrMatrix(ticketCode);
    const repeated = createQrMatrix(ticketCode);
    const other = createQrMatrix(otherCode);

    // Assert
    expect(matrix.size).toBeGreaterThanOrEqual(21);
    expect(repeated.size).toBe(matrix.size);
    expect(other.size).toBe(matrix.size);
    let repeatedDifferences = 0;
    let otherDifferences = 0;
    for (let row = 0; row < matrix.size; row++) {
      for (let column = 0; column < matrix.size; column++) {
        if (matrix.isDark(row, column) !== repeated.isDark(row, column)) {
          repeatedDifferences++;
        }

        if (matrix.isDark(row, column) !== other.isDark(row, column)) {
          otherDifferences++;
        }
      }
    }

    expect(repeatedDifferences).toBe(0);
    expect(otherDifferences).toBeGreaterThan(0);
  });
});
