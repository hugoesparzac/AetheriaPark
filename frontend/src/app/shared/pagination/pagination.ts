import { Component, computed, input, output } from '@angular/core';
import { DEFAULT_PAGE_SIZE, PAGE_SIZES } from './paged-result';

@Component({
  selector: 'app-pagination',
  templateUrl: './pagination.html',
  styleUrl: './pagination.css',
})
export class Pagination {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly disabled = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly pageSizes = PAGE_SIZES;
  protected readonly totalPages = computed(() =>
    this.totalCount() === 0 ? 0 : Math.ceil(this.totalCount() / this.pageSize())
  );
  protected readonly rangeStart = computed(() =>
    this.totalCount() === 0 ? 0 : (this.page() - 1) * this.pageSize() + 1
  );
  protected readonly rangeEnd = computed(() =>
    Math.min(this.page() * this.pageSize(), this.totalCount())
  );
  protected readonly canGoPrevious = computed(() => this.page() > 1);
  protected readonly canGoNext = computed(() => this.page() < this.totalPages());
  protected readonly showPager = computed(
    () => this.totalCount() > 0 && (this.totalPages() > 1 || this.pageSize() !== DEFAULT_PAGE_SIZE)
  );

  protected previous(): void {
    if (!this.disabled() && this.canGoPrevious()) {
      this.pageChange.emit(this.page() - 1);
    }
  }

  protected next(): void {
    if (!this.disabled() && this.canGoNext()) {
      this.pageChange.emit(this.page() + 1);
    }
  }

  protected changePageSize(event: Event): void {
    const value = Number((event.target as HTMLSelectElement).value);
    if (!PAGE_SIZES.some((size) => size === value) || value === this.pageSize()) {
      return;
    }

    this.pageSizeChange.emit(value);
  }
}
