import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
} from '@angular/forms';
import { Employee, EmployeeService } from '../employees/employee.service';
import { User, UserService } from './user.service';

@Component({
  selector: 'app-user-directory',
  imports: [ReactiveFormsModule],
  templateUrl: './user-directory.html',
  styleUrl: './user-directory.css',
})
export class UserDirectory {
  private readonly userService = inject(UserService);
  private readonly employeeService = inject(EmployeeService);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly users = signal<User[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly loading = signal(true);
  protected readonly employeesLoading = signal(true);
  protected readonly busy = signal(false);
  protected readonly saving = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingName = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly eligibleEmployees = computed(() => {
    const accountEmployeeIds = new Set(this.users().map((user) => user.employeeId));
    return this.employees().filter((employee) => !accountEmployeeIds.has(employee.id));
  });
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
    return user.lastLoginAt === null ? 'Sin ingresos' : formatLastLogin(user.lastLoginAt);
  }

  protected editUser(user: User): void {
    this.errorMessage.set(null);
    this.setEditingMode(true);
    this.editingId.set(user.id);
    this.editingName.set(user.employeeName);
    this.form.setValue({
      employeeId: user.employeeId,
      username: user.username,
      password: '',
      isActive: user.isActive,
    });
  }

  protected toggleStatus(user: User): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.userService.updateStatus(user.id, !user.isActive).subscribe({
      next: (updated) => {
        this.busy.set(false);
        this.users.update((users) =>
          users.map((candidate) => (candidate.id === updated.id ? updated : candidate))
        );
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(userErrorMessage(error));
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
    this.userService.remove(user.id).subscribe({
      next: () => {
        this.busy.set(false);
        if (this.editingId() === user.id) {
          this.cancelEdit();
        }

        this.loadUsers();
        this.loadEmployees();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(deleteErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          if (this.editingId() === user.id) {
            this.cancelEdit();
          }

          this.loadUsers();
          this.loadEmployees();
        }
      },
    });
  }

  protected cancelEdit(): void {
    this.errorMessage.set(null);
    this.setEditingMode(false);
    this.editingId.set(null);
    this.editingName.set(null);
    this.resetForm();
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
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.saving.set(false);
        if (editingId === null) {
          this.resetForm();
          this.loadEmployees();
        } else {
          this.cancelEdit();
        }

        this.loadUsers();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.saving.set(false);
        this.errorMessage.set(userErrorMessage(error));
      },
    });
  }

  private setEditingMode(editing: boolean): void {
    this.form.controls.password.setValidators(
      editing ? [optionalStrongPassword] : [strongPassword]
    );
    this.form.controls.password.updateValueAndValidity();
  }

  private resetForm(): void {
    this.form.reset({
      employeeId: '',
      username: '',
      password: '',
      isActive: true,
    });
  }

  private loadUsers(): void {
    this.loading.set(true);
    this.userService.list().subscribe({
      next: (users) => {
        this.users.set(users);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.errorMessage.set('No se pudieron cargar las cuentas de acceso. Intenta nuevamente.');
      },
    });
  }

  private loadEmployees(): void {
    this.employeesLoading.set(true);
    this.employeeService.list().subscribe({
      next: (employees) => {
        this.employees.set(employees);
        this.employeesLoading.set(false);
      },
      error: () => {
        this.employeesLoading.set(false);
        this.errorMessage.set('No se pudieron cargar los empleados. Intenta nuevamente.');
      },
    });
  }
}

function formatLastLogin(value: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return 'Sin ingresos';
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
