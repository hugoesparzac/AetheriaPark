import QRCode from 'qrcode';

export interface QrMatrix {
  size: number;
  isDark(row: number, column: number): boolean;
}

export function createQrMatrix(payload: string): QrMatrix {
  const code = QRCode.create(payload, { errorCorrectionLevel: 'M' });
  const { size, data } = code.modules;
  return {
    size,
    isDark: (row: number, column: number): boolean => data[row * size + column] === 1,
  };
}
