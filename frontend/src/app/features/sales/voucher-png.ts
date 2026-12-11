import { createQrMatrix } from './qr-code';
import { Voucher } from './voucher';

const CardWidth = 720;
const CardHeight = 1080;
const CardScale = 2;

export function downloadVoucherPng(voucher: Voucher): void {
  const canvas = document.createElement('canvas');
  canvas.width = CardWidth * CardScale;
  canvas.height = CardHeight * CardScale;
  drawVoucherPng(canvas, voucher);
  const anchor = document.createElement('a');
  anchor.download = `boleto-${voucher.ticketCode}.png`;
  anchor.href = canvas.toDataURL('image/png');
  document.body.append(anchor);
  anchor.click();
  anchor.remove();
}

function drawVoucherPng(canvas: HTMLCanvasElement, voucher: Voucher): void {
  const context = canvas.getContext('2d');
  if (context === null) {
    return;
  }

  context.scale(CardScale, CardScale);
  context.fillStyle = '#ffffff';
  context.fillRect(0, 0, CardWidth, CardHeight);
  context.fillStyle = '#0f766e';
  context.font = '700 28px sans-serif';
  context.fillText('AetheriaPark', 48, 80);
  context.fillStyle = '#10231f';
  context.font = '700 40px sans-serif';
  context.fillText('Pase de atracción', 48, 140);
  context.font = '700 34px sans-serif';
  context.fillText(truncate(voucher.rideName, 28), 48, 220);
  const details: [string, string][] = [
    ['Comprador', truncate(voucher.buyerName, 32)],
    ['Documento', truncate(voucher.buyerDocumentNumber, 30)],
    ['Fecha', formatDisplayDate(voucher.usageDate)],
    ['Franja', voucher.usageTime.slice(0, 5)],
    ['Precio', `$${voucher.unitPrice.toFixed(2)}`],
  ];
  context.font = '500 24px sans-serif';
  let y = 290;
  for (const [label, value] of details) {
    context.fillStyle = '#4b5f5a';
    context.fillText(label, 48, y);
    context.fillStyle = '#10231f';
    context.fillText(value, 220, y);
    y += 40;
  }

  const matrix = createQrMatrix(voucher.ticketCode);
  const moduleSize = 12;
  const qrTop = 520;
  const qrLeft = Math.floor((CardWidth - matrix.size * moduleSize) / 2);
  context.fillStyle = '#000000';
  for (let row = 0; row < matrix.size; row++) {
    for (let column = 0; column < matrix.size; column++) {
      if (matrix.isDark(row, column)) {
        context.fillRect(
          qrLeft + column * moduleSize,
          qrTop + row * moduleSize,
          moduleSize,
          moduleSize
        );
      }
    }
  }

  context.fillStyle = '#10231f';
  context.font = '700 28px "Courier New", monospace';
  context.textAlign = 'center';
  context.fillText(voucher.ticketCode, CardWidth / 2, qrTop + matrix.size * moduleSize + 64);
  context.textAlign = 'left';
}

function formatDisplayDate(value: string): string {
  const [year, month, day] = value.split('-');
  return `${day}/${month}/${year}`;
}

function truncate(value: string, maxLength: number): string {
  return value.length <= maxLength ? value : `${value.slice(0, maxLength - 1)}…`;
}
