export const DEFAULT_PAGE_SIZE = 10;
export const PAGE_SIZES = [10, 30, 100] as const;

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export function resolvePage(page: number, pageSize: number, totalCount: number): number {
  if (!Number.isFinite(pageSize) || pageSize <= 0) {
    return 1;
  }

  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));
  return Math.min(Math.max(1, page), totalPages);
}

export function paged<T>(
  items: T[],
  page = 1,
  pageSize = DEFAULT_PAGE_SIZE,
  totalCount = items.length
): PagedResult<T> {
  return {
    items,
    page,
    pageSize,
    totalCount,
    totalPages: totalCount === 0 ? 0 : Math.ceil(totalCount / pageSize),
  };
}
