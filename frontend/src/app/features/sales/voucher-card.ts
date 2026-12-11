import { DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { createQrMatrix } from './qr-code';
import { Voucher } from './voucher';

@Component({
  selector: 'app-voucher-card',
  imports: [DecimalPipe],
  templateUrl: './voucher-card.html',
  styleUrl: './voucher-card.css',
})
export class VoucherCard {
  readonly voucher = input.required<Voucher>();
  protected readonly qr = computed(() => {
    const matrix = createQrMatrix(this.voucher().ticketCode);
    let path = '';
    for (let row = 0; row < matrix.size; row++) {
      for (let column = 0; column < matrix.size; column++) {
        if (matrix.isDark(row, column)) {
          path += `M${column} ${row}h1v1h-1z`;
        }
      }
    }

    return { size: matrix.size, path };
  });
  protected readonly qrViewBox = computed(() => {
    const size = this.qr().size;
    return `${-2} ${-2} ${size + 4} ${size + 4}`;
  });

  protected formatDisplayDate(value: string): string {
    const [year, month, day] = value.split('-');
    return `${day}/${month}/${year}`;
  }

  protected formatTime(value: string): string {
    return value.slice(0, 5);
  }
}
