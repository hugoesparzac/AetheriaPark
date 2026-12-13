import { DEFAULT_PAGE_SIZE, PagedResult } from './paged-result';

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
