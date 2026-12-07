import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
} from '@angular/forms';
import { Buyer, BuyerInput } from '../buyers/buyer.service';
import { SaleService } from './sale.service';

@Component({
  selector: 'app-sales-workspace',
  imports: [ReactiveFormsModule],
  templateUrl: './sales-workspace.html',
  styleUrl: './sales-workspace.css',
})
export class SalesWorkspace {
  private readonly saleService = inject(SaleService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private searchTimer: ReturnType<typeof setTimeout> | undefined;
  private searchSequence = 0;

  protected readonly buyers = signal<Buyer[]>([]);
  protected readonly selectedBuyer = signal<Buyer | null>(null);
  protected readonly searching = signal(false);
  protected readonly saving = signal(false);
  protected readonly searchTerm = signal('');
  protected readonly searchError = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly searchControl = this.formBuilder.control('');
  protected readonly buyerForm = this.formBuilder.group({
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
        this.searchBuyers(normalizedSearch);
      }, 300);
    });
    this.destroyRef.onDestroy(() => this.cancelPendingSearch());
  }

  protected selectBuyer(buyer: Buyer): void {
    this.selectedBuyer.set(buyer);
    this.successMessage.set(null);
    this.errorMessage.set(null);
  }

  protected quickRegisterBuyer(): void {
    if (this.saving()) {
      return;
    }

    if (this.buyerForm.invalid) {
      this.errorMessage.set(null);
      this.successMessage.set(null);
      this.buyerForm.markAllAsTouched();
      return;
    }

    const value = this.buyerForm.getRawValue();
    const input: BuyerInput = {
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      documentNumber: value.documentNumber.trim(),
      email: value.email.trim() || null,
      phone: value.phone.trim() || null,
    };
    this.saving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.saleService.quickRegisterBuyer(input).subscribe({
      next: (buyer) => {
        this.saving.set(false);
        this.selectedBuyer.set(buyer);
        this.successMessage.set('Comprador registrado.');
        this.buyerForm.reset({
          firstName: '',
          lastName: '',
          documentNumber: '',
          email: '',
          phone: '',
        });
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.errorMessage.set(buyerErrorMessage(error));
      },
    });
  }

  private searchBuyers(search: string): void {
    this.searchTerm.set(search);
    this.searchError.set(null);
    if (search.length === 0) {
      this.buyers.set([]);
      this.searching.set(false);
      return;
    }

    const sequence = ++this.searchSequence;
    this.searching.set(true);
    this.saleService.searchBuyers(search).subscribe({
      next: (buyers) => {
        if (sequence !== this.searchSequence) {
          return;
        }

        this.buyers.set(buyers);
        this.searching.set(false);
      },
      error: () => {
        if (sequence !== this.searchSequence) {
          return;
        }

        this.buyers.set([]);
        this.searching.set(false);
        this.searchError.set('No se pudieron buscar compradores. Intenta nuevamente.');
      },
    });
  }

  private cancelPendingSearch(): void {
    if (this.searchTimer !== undefined) {
      clearTimeout(this.searchTimer);
      this.searchTimer = undefined;
    }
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

function buyerErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const problem = error.error as {
      detail?: string;
      errors?: Record<string, string[]>;
    } | null;
    if (error.status === 409) {
      return problem?.detail ?? 'No se pudo registrar el comprador por un conflicto de datos.';
    }

    if (error.status === 400) {
      const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
      return firstError ?? problem?.detail ?? 'Revisa los datos del comprador.';
    }
  }

  return 'No se pudo registrar el comprador. Intenta nuevamente.';
}
