import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
} from '@angular/forms';
import { DEFAULT_PAGE_SIZE, resolvePage } from '../../shared/pagination/paged-result';
import { Pagination } from '../../shared/pagination/pagination';
import { Buyer, BuyerInput, BuyerService } from './buyer.service';

@Component({
  selector: 'app-buyer-directory',
  imports: [Pagination, ReactiveFormsModule],
  templateUrl: './buyer-directory.html',
  styleUrl: './buyer-directory.css',
})
export class BuyerDirectory {
  private readonly buyerService = inject(BuyerService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly directoryTitle = viewChild<ElementRef<HTMLElement>>('directoryTitle');
  private readonly formTitle = viewChild<ElementRef<HTMLElement>>('formTitle');
  private readonly firstNameInput = viewChild<ElementRef<HTMLInputElement>>('firstNameInput');
  private readonly formElement = viewChild<ElementRef<HTMLFormElement>>('buyerForm');
  private readonly destroyRef = inject(DestroyRef);
  private loadSequence = 0;
  private hasLoadedOnce = false;
  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly buyers = signal<Buyer[]>([]);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(DEFAULT_PAGE_SIZE);
  protected readonly totalCount = signal(0);
  protected readonly searchTerm = signal('');
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingName = signal<string | null>(null);
  protected readonly loading = signal(true);
  protected readonly searching = signal(false);
  protected readonly busy = signal(false);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly listError = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly validationSummary = signal(false);
  protected readonly searchControl = this.formBuilder.control('');
  protected readonly form = this.formBuilder.group({
    firstName: ['', [trimmedRequired, trimmedMaxLength(100)]],
    lastName: ['', [trimmedRequired, trimmedMaxLength(100)]],
    documentNumber: ['', [trimmedRequired, trimmedMaxLength(30)]],
    email: ['', [trimmedEmail, trimmedMaxLength(255)]],
    phone: ['', [trimmedMaxLength(30)]],
  });

  constructor() {
    this.searchControl.valueChanges.pipe(takeUntilDestroyed()).subscribe((search) => {
      const normalizedSearch = search.trim();
      this.cancelPendingSearch();
      if (normalizedSearch === this.searchTerm()) {
        return;
      }

      this.searchTimer = setTimeout(() => {
        this.searchTimer = undefined;
        this.searchTerm.set(normalizedSearch);
        this.page.set(1);
        this.loadBuyers();
      }, 300);
    });
    this.destroyRef.onDestroy(() => this.cancelPendingSearch());
    this.loadBuyers(false);
  }

  protected emptyStateMessage(): string {
    return this.searchTerm().trim().length > 0
      ? 'No se encontraron compradores con ese criterio.'
      : 'No hay compradores registrados.';
  }

  protected editBuyer(buyer: Buyer): void {
    this.editingId.set(buyer.id);
    this.editingName.set(`${buyer.firstName} ${buyer.lastName}`);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.validationSummary.set(false);
    this.form.setValue({
      firstName: buyer.firstName,
      lastName: buyer.lastName,
      documentNumber: buyer.documentNumber,
      email: buyer.email ?? '',
      phone: buyer.phone ?? '',
    });
    this.firstNameInput()?.nativeElement.focus();
  }

  protected cancelEdit(): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.validationSummary.set(false);
    this.clearEditState();
    this.formTitle()?.nativeElement.focus();
  }

  protected deleteBuyer(buyer: Buyer): void {
    if (this.busy()) {
      return;
    }

    if (!window.confirm(`¿Eliminar al comprador "${buyer.firstName} ${buyer.lastName}"?`)) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.buyerService.remove(buyer.id).subscribe({
      next: () => {
        this.busy.set(false);
        if (this.editingId() === buyer.id) {
          this.cancelEdit();
        } else {
          this.directoryTitle()?.nativeElement.focus();
        }

        this.successMessage.set('Comprador eliminado.');
        this.loadBuyers(false);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(deleteErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          if (this.editingId() === buyer.id) {
            this.clearEditState();
          }

          this.loadBuyers(false);
        }
      },
    });
  }

  protected submit(): void {
    if (this.busy()) {
      return;
    }

    if (this.form.invalid) {
      this.errorMessage.set(null);
      this.successMessage.set(null);
      this.validationSummary.set(true);
      this.form.markAllAsTouched();
      this.focusFirstInvalidControl();
      return;
    }

    const value = this.form.getRawValue();
    const input: BuyerInput = {
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      documentNumber: value.documentNumber.trim(),
      email: value.email.trim() || null,
      phone: value.phone.trim() || null,
    };

    this.busy.set(true);
    this.saving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.validationSummary.set(false);
    const editingId = this.editingId();
    const request =
      editingId === null
        ? this.buyerService.create(input)
        : this.buyerService.update(editingId, input);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.saving.set(false);
        this.clearEditState();
        if (editingId === null) {
          this.cancelPendingSearch();
          this.searchControl.setValue('', { emitEvent: false });
          this.searchTerm.set('');
          this.successMessage.set('Comprador registrado.');
          this.page.set(1);
          this.loadBuyers(false);
          this.firstNameInput()?.nativeElement.focus();
        } else {
          this.successMessage.set('Comprador actualizado.');
          this.loadBuyers(false);
          this.formTitle()?.nativeElement.focus();
        }
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.saving.set(false);
        this.errorMessage.set(buyerErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          this.clearEditState();
          this.loadBuyers(false);
        }
      },
    });
  }

  private focusFirstInvalidControl(): void {
    const fields = [
      ['firstName', 'buyer-first-name'],
      ['lastName', 'buyer-last-name'],
      ['documentNumber', 'buyer-document'],
      ['email', 'buyer-email'],
      ['phone', 'buyer-phone'],
    ] as const;
    const invalidField = fields.find(([name]) => this.form.controls[name].invalid);
    if (invalidField === undefined) {
      return;
    }

    const element = this.formElement()?.nativeElement.querySelector(
      `#${invalidField[1]}`
    ) as HTMLElement | null;
    element?.focus();
  }

  private clearEditState(): void {
    this.editingId.set(null);
    this.editingName.set(null);
    this.form.reset({
      firstName: '',
      lastName: '',
      documentNumber: '',
      email: '',
      phone: '',
    });
  }

  private cancelPendingSearch(): void {
    if (this.searchTimer !== undefined) {
      clearTimeout(this.searchTimer);
      this.searchTimer = undefined;
    }
  }

  protected changePage(page: number): void {
    if (page === this.page()) {
      return;
    }

    this.page.set(page);
    this.loadBuyers(false);
  }

  protected changePageSize(pageSize: number): void {
    if (pageSize === this.pageSize()) {
      return;
    }

    this.pageSize.set(pageSize);
    this.page.set(1);
    this.loadBuyers(false);
  }

  private loadBuyers(showSearching = true): void {
    const sequence = ++this.loadSequence;
    const initialLoad = !this.hasLoadedOnce;
    if (initialLoad) {
      this.loading.set(true);
    } else if (showSearching) {
      this.searching.set(true);
    }

    this.listError.set(null);
    this.buyerService.list(this.searchTerm(), this.page(), this.pageSize()).subscribe({
      next: (result) => {
        if (sequence !== this.loadSequence) {
          return;
        }

        const resolvedPage = resolvePage(this.page(), this.pageSize(), result.totalCount);
        if (resolvedPage !== this.page()) {
          this.hasLoadedOnce = true;
          this.page.set(resolvedPage);
          this.loadBuyers(showSearching);
          return;
        }

        this.hasLoadedOnce = true;
        this.buyers.set(result.items);
        this.totalCount.set(result.totalCount);
        this.loading.set(false);
        this.searching.set(false);
      },
      error: () => {
        if (sequence !== this.loadSequence) {
          return;
        }

        this.loading.set(false);
        this.searching.set(false);
        this.listError.set('No se pudieron cargar los compradores. Intenta nuevamente.');
      },
    });
  }
}

function trimmedRequired(control: AbstractControl): ValidationErrors | null {
  const value = (control.value as string | null) ?? '';
  return value.trim().length > 0 ? null : { blank: true };
}

function trimmedMaxLength(maxLength: number) {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = (control.value as string | null) ?? '';
    return value.trim().length <= maxLength ? null : { trimmedMaxLength: true };
  };
}

function trimmedEmail(control: AbstractControl): ValidationErrors | null {
  const value = ((control.value as string | null) ?? '').trim();
  if (value.length === 0) {
    return null;
  }

  const atIndex = value.lastIndexOf('@');
  const host = atIndex > 0 ? value.slice(atIndex + 1) : '';
  const isValid =
    /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value) &&
    !value.endsWith('.') &&
    atIndex === value.indexOf('@') &&
    !host.startsWith('[');
  return isValid ? null : { email: true };
}

function deleteErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    if (error.status === 404) {
      return detail ?? 'El comprador ya no existe.';
    }

    if (error.status === 409) {
      return detail ?? 'No se puede eliminar este comprador.';
    }
  }

  return 'No se pudo eliminar el comprador. Intenta nuevamente.';
}

function buyerErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'El comprador ya no existe.';
    }

    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'No se pudo guardar el comprador por un conflicto de datos.';
    }

    if (error.status === 400) {
      const problem = error.error as {
        detail?: string;
        errors?: Record<string, string[]>;
      } | null;
      const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
      return firstError ?? problem?.detail ?? 'Revisa los datos del formulario.';
    }
  }

  return 'No se pudo guardar el comprador. Intenta nuevamente.';
}
