import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
} from '@angular/forms';
import { DEFAULT_PAGE_SIZE, resolvePage } from '../../shared/pagination/paged-result';
import { Pagination } from '../../shared/pagination/pagination';
import { EmployeeOption, User, UserService } from './user.service';

@Component({
  selector: 'app-user-directory',
  imports: [Pagination, ReactiveFormsModule],
  templateUrl: './user-directory.html',
  styleUrl: './user-directory.css',
})
export class UserDirectory {
  private readonly userService = inject(UserService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly usernameInput = viewChild<ElementRef<HTMLInputElement>>('usernameInput');
  private readonly formTitle = viewChild<ElementRef<HTMLElement>>('formTitle');

  protected readonly users = signal<User[]>([]);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(DEFAULT_PAGE_SIZE);
  protected readonly totalCount = signal(0);
  protected readonly employees = signal<EmployeeOption[]>([]);
  protected readonly loading = signal(true);
  protected readonly refreshing = signal(false);
  protected readonly employeesLoading = signal(true);
  protected readonly busy = signal(false);
  protected readonly saving = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingName = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly statusMessage = signal<string | null>(null);
  protected readonly usersError = signal<string | null>(null);
  protected readonly employeesError = signal<string | null>(null);
  protected readonly form = this.formBuilder.group({
    employeeId: ['', [trimmedRequired]],
    username: ['', [trimmedRequired, trimmedMaxLength(50)]],
    password: ['', [strongPassword]],
    isActive: true,
  });

  constructor() {
    this.loadUsers();
    this.loadEmployees();
  }

  protected roleLabel(role: User['role']): string {
    return role === 'Admin' ? 'Administrador' : 'Operador de atracciones';
  }

  protected lastLoginLabel(user: User): string {
    if (user.lastLoginAt === null) {
      return 'Sin ingresos';
    }

    return formatLastLogin(user.lastLoginAt) ?? 'Fecha inválida';
  }

  protected editUser(user: User): void {
    this.errorMessage.set(null);
    this.statusMessage.set(null);
    this.setEditingMode(true);
    this.editingId.set(user.id);
    this.editingName.set(user.employeeName);
    this.form.setValue({
      employeeId: user.employeeId,
      username: user.username,
      password: '',
      isActive: user.isActive,
    });
    this.usernameInput()?.nativeElement.focus();
  }

  protected toggleStatus(user: User): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.statusMessage.set(null);
    this.userService.updateStatus(user.id, !user.isActive).subscribe({
      next: (updated) => {
        this.busy.set(false);
        this.users.update((users) =>
          users.map((candidate) => (candidate.id === updated.id ? updated : candidate))
        );
        if (this.editingId() === updated.id) {
          this.form.controls.isActive.setValue(updated.isActive);
        }

        this.statusMessage.set(updated.isActive ? 'Cuenta activada.' : 'Cuenta desactivada.');
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(userErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          if (this.editingId() === user.id) {
            this.clearEditState();
            this.formTitle()?.nativeElement.focus();
          }

          this.loadUsers(false);
          this.loadEmployees();
        }
      },
    });
  }

  protected deleteUser(user: User): void {
    if (this.busy()) {
      return;
    }

    if (!window.confirm(`¿Eliminar la cuenta de acceso de "${user.employeeName}"?`)) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.statusMessage.set(null);
    this.userService.remove(user.id).subscribe({
      next: () => {
        this.busy.set(false);
        if (this.editingId() === user.id) {
          this.clearEditState();
          this.formTitle()?.nativeElement.focus();
        }

        this.statusMessage.set('Cuenta de acceso eliminada.');
        this.loadUsers(false);
        this.loadEmployees();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(deleteErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          if (this.editingId() === user.id) {
            this.clearEditState();
            this.formTitle()?.nativeElement.focus();
          }

          this.loadUsers(false);
          this.loadEmployees();
        }
      },
    });
  }

  protected cancelEdit(): void {
    this.errorMessage.set(null);
    this.clearEditState();
    this.formTitle()?.nativeElement.focus();
  }

  protected submit(): void {
    if (this.busy() || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const username = value.username.trim();
    const editingId = this.editingId();
    const request =
      editingId === null
        ? this.userService.create({
            employeeId: value.employeeId,
            username,
            password: value.password,
            isActive: value.isActive,
          })
        : this.userService.update(editingId, {
            username,
            password: value.password.trim().length === 0 ? null : value.password,
            isActive: value.isActive,
          });

    this.busy.set(true);
    this.saving.set(true);
    this.errorMessage.set(null);
    this.statusMessage.set(null);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.saving.set(false);
        if (editingId === null) {
          this.statusMessage.set('Cuenta de acceso creada.');
          this.resetForm();
          this.loadEmployees();
          this.usernameInput()?.nativeElement.focus();
        } else {
          this.statusMessage.set('Cuenta de acceso actualizada.');
          this.clearEditState();
          this.formTitle()?.nativeElement.focus();
        }

        this.loadUsers(false);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.saving.set(false);
        this.errorMessage.set(userErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          if (this.editingId() !== null) {
            this.clearEditState();
            this.formTitle()?.nativeElement.focus();
          }

          this.loadUsers(false);
          this.loadEmployees();
        }
      },
    });
  }

  private setEditingMode(editing: boolean): void {
    this.form.controls.password.setValidators(
      editing ? [optionalStrongPassword] : [strongPassword]
    );
    this.form.controls.password.updateValueAndValidity();
  }

  private clearEditState(): void {
    this.setEditingMode(false);
    this.editingId.set(null);
    this.editingName.set(null);
    this.resetForm();
  }

  private resetForm(): void {
    this.form.reset({
      employeeId: '',
      username: '',
      password: '',
      isActive: true,
    });
  }

  protected changePage(page: number): void {
    if (page === this.page()) {
      return;
    }

    this.page.set(page);
    this.loadUsers(false);
  }

  protected changePageSize(pageSize: number): void {
    if (pageSize === this.pageSize()) {
      return;
    }

    this.pageSize.set(pageSize);
    this.page.set(1);
    this.loadUsers(false);
  }

  private loadUsers(initial = true): void {
    if (initial) {
      this.loading.set(true);
    } else {
      this.refreshing.set(true);
    }

    this.usersError.set(null);
    this.userService.list(this.page(), this.pageSize()).subscribe({
      next: (result) => {
        const resolvedPage = resolvePage(this.page(), this.pageSize(), result.totalCount);
        if (resolvedPage !== this.page()) {
          this.page.set(resolvedPage);
          this.loadUsers(false);
          return;
        }

        this.users.set(result.items);
        this.totalCount.set(result.totalCount);
        this.loading.set(false);
        this.refreshing.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.refreshing.set(false);
        this.usersError.set('No se pudieron cargar las cuentas de acceso. Intenta nuevamente.');
      },
    });
  }

  private loadEmployees(): void {
    this.employeesLoading.set(true);
    this.employeesError.set(null);
    this.userService.availableEmployees().subscribe({
      next: (employees) => {
        this.employees.set(employees);
        this.employeesLoading.set(false);
      },
      error: () => {
        this.employeesLoading.set(false);
        this.employeesError.set('No se pudieron cargar los empleados. Intenta nuevamente.');
      },
    });
  }
}

function formatLastLogin(value: string): string | null {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return null;
  }

  const day = String(date.getDate()).padStart(2, '0');
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const year = date.getFullYear();
  const hours = String(date.getHours()).padStart(2, '0');
  const minutes = String(date.getMinutes()).padStart(2, '0');
  return `${day}/${month}/${year} ${hours}:${minutes}`;
}

function trimmedRequired(control: AbstractControl): ValidationErrors | null {
  const value = (control.value as string | null) ?? '';
  return value.trim().length > 0 ? null : { required: true };
}

function trimmedMaxLength(maxLength: number) {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = (control.value as string | null) ?? '';
    return value.trim().length <= maxLength ? null : { maxlength: true };
  };
}

function strongPassword(control: AbstractControl): ValidationErrors | null {
  const value = (control.value as string | null) ?? '';
  if (value.length === 0) {
    return { required: true };
  }

  return passwordComplexity(value);
}

function optionalStrongPassword(control: AbstractControl): ValidationErrors | null {
  const value = (control.value as string | null) ?? '';
  return value.trim().length === 0 ? null : passwordComplexity(value);
}

function passwordComplexity(value: string): ValidationErrors | null {
  const errors: ValidationErrors = {};
  if (value.length < 8) {
    errors['minlength'] = true;
  }

  if (value.length > 128) {
    errors['maxlength'] = true;
  }

  if (!/[A-Z]/.test(value)) {
    errors['uppercase'] = true;
  }

  if (!/[a-z]/.test(value)) {
    errors['lowercase'] = true;
  }

  if (!/\d/.test(value)) {
    errors['digit'] = true;
  }

  if (!/[^A-Za-z0-9]/.test(value)) {
    errors['special'] = true;
  }

  return Object.keys(errors).length > 0 ? errors : null;
}

function deleteErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'La cuenta de acceso ya no existe.';
    }

    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'No se puede eliminar esta cuenta de acceso.';
    }
  }

  return 'No se pudo eliminar la cuenta de acceso. Intenta nuevamente.';
}

function userErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'La cuenta de acceso ya no existe.';
    }

    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'Ya existe una cuenta con esos datos.';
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

  return 'No se pudo guardar la cuenta de acceso. Intenta nuevamente.';
}
