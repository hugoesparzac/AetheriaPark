import { signal } from '@angular/core';
import { DEFAULT_PAGE_SIZE, PAGE_SIZES, resolvePage } from './paged-result';

export abstract class PagedDirectory {
  protected readonly page = signal(1);
  protected readonly pageSize = signal(DEFAULT_PAGE_SIZE);
  protected readonly totalCount = signal(0);
  private loadSequence = 0;

  protected beginLoad(): number {
    return ++this.loadSequence;
  }

  protected isCurrentLoad(sequence: number): boolean {
    return sequence === this.loadSequence;
  }

  protected reconcilePage(totalCount: number): boolean {
    this.totalCount.set(totalCount);
    const resolvedPage = resolvePage(this.page(), this.pageSize(), totalCount);
    if (resolvedPage === this.page()) {
      return false;
    }

    this.page.set(resolvedPage);
    return true;
  }

  protected goToPage(page: number, reload: () => void): void {
    if (page === this.page()) {
      return;
    }

    this.page.set(page);
    reload();
  }

  protected setPageSize(pageSize: number, reload: () => void): void {
    if (!PAGE_SIZES.some((size) => size === pageSize) || pageSize === this.pageSize()) {
      return;
    }

    this.pageSize.set(pageSize);
    this.page.set(1);
    reload();
  }
}
