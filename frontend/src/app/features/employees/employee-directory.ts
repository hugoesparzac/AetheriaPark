import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  NonNullableFormBuilder,
  ReactiveFormsModule,
  AbstractControl,
  ValidationErrors,
} from '@angular/forms';
import { DEFAULT_PAGE_SIZE, resolvePage } from '../../shared/pagination/paged-result';
import { Pagination } from '../../shared/pagination/pagination';
import { RideOption, RideService } from '../rides/ride.service';
import { Employee, EmployeeInput, EmployeeService } from './employee.service';

@Component({
  selector: 'app-employee-directory',
  imports: [Pagination, ReactiveFormsModule],
  templateUrl: './employee-directory.html',
  styleUrl: './employee-directory.css',
})
export class EmployeeDirectory {
  private readonly employeeService = inject(EmployeeService);
  private readonly rideService = inject(RideService);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(DEFAULT_PAGE_SIZE);
  protected readonly totalCount = signal(0);
  protected readonly rides = signal<RideOption[]>([]);
  protected readonly selectedRideIds = signal<string[]>([]);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingName = signal<string | null>(null);
  protected readonly employeesLoading = signal(true);
  protected readonly ridesLoading = signal(true);
  protected readonly busy = signal(false);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly listError = signal<string | null>(null);
  protected readonly ridesError = signal<string | null>(null);
  protected readonly form = this.formBuilder.group({
    firstName: ['', [trimmedRequired, trimmedMaxLength(100)]],
    lastName: ['', [trimmedRequired, trimmedMaxLength(100)]],
    documentNumber: ['', [trimmedRequired, trimmedMaxLength(30)]],
    email: ['', [trimmedRequired, trimmedEmail, trimmedMaxLength(255)]],
    phone: ['', [trimmedMaxLength(30)]],
    role: this.formBuilder.control<'Admin' | 'RideOperator'>('RideOperator'),
  });

  constructor() {
    this.form.controls.role.valueChanges.pipe(takeUntilDestroyed()).subscribe((role) => {
      if (role === 'Admin') {
        this.selectedRideIds.set([]);
      }
    });
    this.loadEmployees();
    this.loadRides();
  }

  protected roleLabel(role: Employee['role']): string {
    return role === 'Admin' ? 'Administrador' : 'Operador de atracciones';
  }

  protected assignedRidesLabel(employee: Employee): string {
    if (employee.assignedRides.length === 0) {
      return 'Sin asignaciones';
    }

    return employee.assignedRides.map((ride) => ride.rideName).join(', ');
  }

  protected isRideOperator(): boolean {
    return this.form.controls.role.value === 'RideOperator';
  }

  protected hasRide(rideId: string): boolean {
    return this.selectedRideIds().includes(rideId);
  }

  protected toggleRide(rideId: string, event: Event): void {
    const checked = (event.target as HTMLInputElement).checked;
    this.selectedRideIds.update((rideIds) =>
      checked ? [...rideIds, rideId] : rideIds.filter((id) => id !== rideId)
    );
  }

  protected editEmployee(employee: Employee): void {
    this.editingId.set(employee.id);
    this.editingName.set(`${employee.firstName} ${employee.lastName}`);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.form.setValue({
      firstName: employee.firstName,
      lastName: employee.lastName,
      documentNumber: employee.documentNumber,
      email: employee.email,
      phone: employee.phone ?? '',
      role: employee.role,
    });
    this.selectedRideIds.set(employee.assignedRides.map((ride) => ride.rideId));
  }

  protected cancelEdit(): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.clearEditState();
  }

  private clearEditState(): void {
    this.editingId.set(null);
    this.editingName.set(null);
    this.resetForm();
  }

  protected deleteEmployee(employee: Employee): void {
    if (this.busy()) {
      return;
    }

    if (!window.confirm(`¿Eliminar al empleado "${employee.firstName} ${employee.lastName}"?`)) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.employeeService.remove(employee.id).subscribe({
      next: () => {
        this.busy.set(false);
        if (this.editingId() === employee.id) {
          this.cancelEdit();
        }

        this.loadEmployees();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(deleteErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          if (this.editingId() === employee.id) {
            this.clearEditState();
          }

          this.loadEmployees();
        }
      },
    });
  }

  protected submit(): void {
    if (this.busy() || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const input: EmployeeInput = {
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      documentNumber: value.documentNumber.trim(),
      email: value.email.trim(),
      phone: value.phone.trim() || null,
      role: value.role,
      rideIds: this.isRideOperator() ? this.selectedRideIds() : [],
    };

    this.busy.set(true);
    this.saving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    const editingId = this.editingId();
    const request =
      editingId === null
        ? this.employeeService.create(input)
        : this.employeeService.update(editingId, input);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.saving.set(false);
        this.clearEditState();
        if (editingId === null) {
          this.page.set(1);
          this.successMessage.set('Empleado registrado.');
        } else {
          this.successMessage.set('Empleado actualizado.');
        }

        this.loadEmployees();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.saving.set(false);
        this.errorMessage.set(employeeErrorMessage(error));
        if (error instanceof HttpErrorResponse && error.status === 404) {
          this.clearEditState();
          this.loadEmployees();
        }
      },
    });
  }

  private resetForm(): void {
    this.form.reset({
      firstName: '',
      lastName: '',
      documentNumber: '',
      email: '',
      phone: '',
      role: 'RideOperator',
    });
    this.selectedRideIds.set([]);
  }

  protected changePage(page: number): void {
    if (page === this.page()) {
      return;
    }

    this.page.set(page);
    this.loadEmployees();
  }

  protected changePageSize(pageSize: number): void {
    if (pageSize === this.pageSize()) {
      return;
    }

    this.pageSize.set(pageSize);
    this.page.set(1);
    this.loadEmployees();
  }

  private loadEmployees(): void {
    this.employeesLoading.set(true);
    this.listError.set(null);
    this.employeeService.list(this.page(), this.pageSize()).subscribe({
      next: (result) => {
        const resolvedPage = resolvePage(this.page(), this.pageSize(), result.totalCount);
        if (resolvedPage !== this.page()) {
          this.page.set(resolvedPage);
          this.loadEmployees();
          return;
        }

        this.employees.set(result.items);
        this.totalCount.set(result.totalCount);
        this.employeesLoading.set(false);
        this.listError.set(null);
      },
      error: () => {
        this.employeesLoading.set(false);
        this.listError.set('No se pudieron cargar los empleados. Intenta nuevamente.');
      },
    });
  }

  private loadRides(): void {
    this.ridesLoading.set(true);
    this.ridesError.set(null);
    this.rideService.options().subscribe({
      next: (rides) => {
        this.rides.set(rides);
        this.ridesLoading.set(false);
        this.ridesError.set(null);
      },
      error: () => {
        this.ridesLoading.set(false);
        this.ridesError.set('No se pudieron cargar las atracciones. Intenta nuevamente.');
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

  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value) ? null : { email: true };
}

function deleteErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    if (error.status === 404) {
      return detail ?? 'El empleado ya no existe.';
    }

    if (error.status === 409) {
      return detail ?? 'No se puede eliminar este empleado.';
    }
  }

  return 'No se pudo eliminar el empleado. Intenta nuevamente.';
}

function employeeErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'El empleado ya no existe.';
    }

    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'Ya existe un empleado con esos datos.';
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

  return 'No se pudo guardar el empleado. Intenta nuevamente.';
}
