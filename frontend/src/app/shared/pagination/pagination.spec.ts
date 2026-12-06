import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DEFAULT_PAGE_SIZE, PAGE_SIZES } from './paged-result';
import { Pagination } from './pagination';

@Component({
  imports: [Pagination],
  template: `
    <app-pagination
      [page]="page()"
      [pageSize]="pageSize()"
      [totalCount]="totalCount()"
      [disabled]="disabled()"
      (pageChange)="page.set($event)"
      (pageSizeChange)="pageSizeChanges.push($event)"
    />
  `,
})
class PaginationHost {
  readonly page = signal(1);
  readonly pageSize = signal(10);
  readonly totalCount = signal(25);
  readonly disabled = signal(false);
  readonly pageSizeChanges: number[] = [];
}

describe('Pagination', () => {
  it('pagination_rendersRangeAndNavigatesThroughPages', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const element = fixture.nativeElement as HTMLElement;
    const buttons = Array.from(element.querySelectorAll('button'));
    const previous = buttons[0];
    const next = buttons[1];
    const ariaDisabled = (button: HTMLButtonElement) =>
      button.getAttribute('aria-disabled') === 'true';

    // Assert first page
    expect(element.textContent).toContain('Mostrando 1–10 de 25');
    expect(element.textContent).toContain('Página 1 de 3');
    expect(ariaDisabled(previous)).toBe(true);
    expect(ariaDisabled(next)).toBe(false);

    // Act next page
    next.click();
    fixture.detectChanges();

    // Assert second page
    expect(host.page()).toBe(2);
    expect(element.textContent).toContain('Mostrando 11–20 de 25');
    expect(element.textContent).toContain('Página 2 de 3');
    expect(ariaDisabled(previous)).toBe(false);
    expect(ariaDisabled(next)).toBe(false);

    // Act last page
    next.click();
    fixture.detectChanges();

    // Assert last page
    expect(host.page()).toBe(3);
    expect(element.textContent).toContain('Mostrando 21–25 de 25');
    expect(ariaDisabled(next)).toBe(true);
  });

  it('pagination_keepsFocusWhenReachingLastPage', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.componentInstance.totalCount.set(20);
    fixture.detectChanges();
    const button = (fixture.nativeElement as HTMLElement).querySelectorAll('button')[1];
    button.focus();

    // Act
    button.click();
    fixture.detectChanges();

    // Assert
    expect(document.activeElement).toBe(button);
    expect(button.getAttribute('aria-disabled')).toBe('true');
  });

  it('pagination_emitsSelectedPageSize', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const select = (fixture.nativeElement as HTMLElement).querySelector(
      'select'
    ) as HTMLSelectElement;

    // Act
    select.value = '30';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    // Assert
    expect(host.pageSizeChanges).toEqual([30]);
  });

  it('pagination_ignoresInvalidPageSize', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const select = (fixture.nativeElement as HTMLElement).querySelector(
      'select'
    ) as HTMLSelectElement;
    const tamperedOption = document.createElement('option');
    tamperedOption.value = '25';
    tamperedOption.text = '25';
    select.appendChild(tamperedOption);

    // Act
    select.value = '25';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    // Assert
    expect(host.pageSizeChanges).toEqual([]);
  });

  it('pagination_ignoresRepeatedPageSize', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const select = (fixture.nativeElement as HTMLElement).querySelector(
      'select'
    ) as HTMLSelectElement;

    // Act
    select.value = '10';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    // Assert
    expect(host.pageSizeChanges).toEqual([]);
  });

  it('pagination_disablesControlsWhileBusy', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.componentInstance.disabled.set(true);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const element = fixture.nativeElement as HTMLElement;
    const select = element.querySelector('select') as HTMLSelectElement;
    const buttons = Array.from(element.querySelectorAll('button'));

    // Act
    buttons[1].click();
    fixture.detectChanges();

    // Assert
    expect(select.disabled).toBe(true);
    expect(buttons.every((button) => button.getAttribute('aria-disabled') === 'true')).toBe(true);
    expect(host.page()).toBe(1);
  });

  it('pagination_selectsCurrentPageSize', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.componentInstance.pageSize.set(30);
    fixture.componentInstance.totalCount.set(60);

    // Act
    fixture.detectChanges();
    const select = (fixture.nativeElement as HTMLElement).querySelector(
      'select'
    ) as HTMLSelectElement;
    const selectedOption = Array.from(select.options).find((option) => option.selected);

    // Assert
    expect(select.value).toBe('30');
    expect(selectedOption?.value).toBe('30');
  });

  it('pagination_hidesWhenThereAreNoPages', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.componentInstance.totalCount.set(0);

    // Act
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    // Assert
    expect(element.querySelector('nav')).toBeNull();
    expect(element.textContent).not.toContain('Mostrando');
  });

  it('pagination_keepsPageSizeSelectorWhenNonDefaultSizeFitsOnePage', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.componentInstance.totalCount.set(10);
    fixture.componentInstance.pageSize.set(30);

    // Act
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const select = element.querySelector('select') as HTMLSelectElement;

    // Assert
    expect(select).not.toBeNull();
    expect(select.value).toBe('30');
    expect(element.textContent).toContain('Mostrando 1–10 de 10');
    expect(element.textContent).toContain('Página 1 de 1');
  });

  it('pagination_usesDefaultPageSizeAsFirstAllowedOption', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.componentInstance.pageSize.set(DEFAULT_PAGE_SIZE);
    fixture.componentInstance.totalCount.set(DEFAULT_PAGE_SIZE);

    // Act
    fixture.detectChanges();
    const nav = (fixture.nativeElement as HTMLElement).querySelector('nav');

    // Assert
    expect(PAGE_SIZES[0]).toBe(DEFAULT_PAGE_SIZE);
    expect(nav).toBeNull();
  });

  it('pagination_hidesWhenEverythingFitsOnOnePage', () => {
    // Arrange
    TestBed.configureTestingModule({ imports: [PaginationHost] });
    const fixture = TestBed.createComponent(PaginationHost);
    fixture.componentInstance.totalCount.set(10);

    // Act
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    // Assert
    expect(element.querySelector('nav')).toBeNull();
  });
});
