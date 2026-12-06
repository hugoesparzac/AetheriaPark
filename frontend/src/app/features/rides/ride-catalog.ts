import { HttpErrorResponse } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { AuthService } from '../../core/auth/auth.service';
import { DEFAULT_PAGE_SIZE, resolvePage } from '../../shared/pagination/paged-result';
import { Pagination } from '../../shared/pagination/pagination';
import { Ride, RideInput, RideSchedule, RideScheduleInput, RideService } from './ride.service';

@Component({
  selector: 'app-ride-catalog',
  imports: [DecimalPipe, Pagination, ReactiveFormsModule],
  templateUrl: './ride-catalog.html',
  styleUrl: './ride-catalog.css',
})
export class RideCatalog {
  private readonly rideService = inject(RideService);
  private readonly authService = inject(AuthService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private schedulesRequestId = 0;

  protected readonly isRideOperator = computed(
    () => this.authService.session()?.role === 'RideOperator'
  );
  protected readonly rides = signal<Ride[]>([]);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(DEFAULT_PAGE_SIZE);
  protected readonly totalCount = signal(0);
  protected readonly ridesLoading = signal(true);
  protected readonly schedules = signal<RideSchedule[]>([]);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingScheduleId = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly listError = signal<string | null>(null);
  protected readonly scheduleError = signal<string | null>(null);
  protected readonly editingRide = computed(
    () => this.rides().find((ride) => ride.id === this.editingId()) ?? null
  );
  protected readonly weekDays = [
    { value: '0', label: 'Domingo' },
    { value: '1', label: 'Lunes' },
    { value: '2', label: 'Martes' },
    { value: '3', label: 'Miércoles' },
    { value: '4', label: 'Jueves' },
    { value: '5', label: 'Viernes' },
    { value: '6', label: 'Sábado' },
  ];
  protected readonly form = this.formBuilder.group({
    name: ['', [Validators.required, trimmedRequired, trimmedMaxLength(100)]],
    description: ['', [trimmedMaxLength(500)]],
    ticketPrice: [
      0,
      [Validators.required, Validators.min(0.01), Validators.max(99999999.99), maxTwoDecimals],
    ],
    isActive: [true],
  });
  protected readonly scheduleForm = this.formBuilder.group(
    {
      dayOfWeek: ['daily'],
      startTime: ['10:00', Validators.required],
      endTime: ['12:00', Validators.required],
      slotDurationMinutes: [30, [Validators.required, Validators.min(1), integer]],
      slotCapacity: [20, [Validators.required, Validators.min(1), integer]],
    },
    { validators: scheduleWindowValidator }
  );

  constructor() {
    this.loadRides();
  }

  protected editRide(ride: Ride): void {
    this.editingId.set(ride.id);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.scheduleError.set(null);
    this.resetScheduleForm();
    this.loadSchedules(ride.id);
    this.form.setValue({
      name: ride.name,
      description: ride.description ?? '',
      ticketPrice: ride.ticketPrice,
      isActive: ride.isActive,
    });
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
    this.schedulesRequestId++;
    this.schedules.set([]);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.scheduleError.set(null);
    this.resetForm();
    this.resetScheduleForm();
  }

  protected deleteRide(ride: Ride): void {
    if (!window.confirm(`¿Eliminar la atracción "${ride.name}"?`)) {
      return;
    }

    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.rideService.remove(ride.id).subscribe({
      next: () => {
        if (this.editingId() === ride.id) {
          this.cancelEdit();
        }

        this.loadRides();
      },
      error: (error: unknown) => this.errorMessage.set(rideErrorMessage(error)),
    });
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const input: RideInput = {
      name: value.name.trim(),
      description: value.description.trim() || null,
      ticketPrice: value.ticketPrice,
      isActive: value.isActive,
    };
    const editingId = this.editingId();

    this.errorMessage.set(null);
    this.successMessage.set(null);
    const request =
      editingId === null
        ? this.rideService.create(input)
        : this.rideService.update(editingId, input);
    request.subscribe({
      next: () => {
        this.editingId.set(null);
        this.resetForm();
        if (editingId === null) {
          this.page.set(1);
          this.successMessage.set('Atracción registrada.');
        } else {
          this.successMessage.set('Atracción actualizada.');
        }

        this.loadRides();
      },
      error: (error: unknown) => this.errorMessage.set(rideErrorMessage(error)),
    });
  }

  protected editSchedule(schedule: RideSchedule): void {
    this.editingScheduleId.set(schedule.id);
    this.scheduleError.set(null);
    this.scheduleForm.setValue({
      dayOfWeek: schedule.dayOfWeek === null ? 'daily' : String(schedule.dayOfWeek),
      startTime: this.formatTime(schedule.startTime),
      endTime: this.formatTime(schedule.endTime),
      slotDurationMinutes: schedule.slotDurationMinutes,
      slotCapacity: schedule.slotCapacity,
    });
  }

  protected removeSchedule(schedule: RideSchedule): void {
    const rideId = this.editingId();
    if (
      rideId === null ||
      !window.confirm(`¿Eliminar el horario de ${this.dayLabel(schedule.dayOfWeek)}?`)
    ) {
      return;
    }

    this.scheduleError.set(null);
    this.rideService.removeSchedule(rideId, schedule.id).subscribe({
      next: () => {
        if (this.editingScheduleId() === schedule.id) {
          this.resetScheduleForm();
        }

        this.loadSchedules(rideId);
      },
      error: (error: unknown) => this.scheduleError.set(scheduleErrorMessage(error)),
    });
  }

  protected cancelScheduleEdit(): void {
    this.editingScheduleId.set(null);
    this.scheduleError.set(null);
    this.resetScheduleForm();
  }

  protected submitSchedule(): void {
    if (this.scheduleForm.invalid) {
      this.scheduleForm.markAllAsTouched();
      return;
    }

    const rideId = this.editingId();
    if (rideId === null) {
      return;
    }

    const value = this.scheduleForm.getRawValue();
    const input: RideScheduleInput = {
      dayOfWeek: value.dayOfWeek === 'daily' ? null : Number(value.dayOfWeek),
      startTime: `${value.startTime}:00`,
      endTime: `${value.endTime}:00`,
      slotDurationMinutes: value.slotDurationMinutes,
      slotCapacity: value.slotCapacity,
    };

    const editingScheduleId = this.editingScheduleId();
    const request =
      editingScheduleId === null
        ? this.rideService.createSchedule(rideId, input)
        : this.rideService.updateSchedule(rideId, editingScheduleId, input);

    this.scheduleError.set(null);
    request.subscribe({
      next: () => {
        this.resetScheduleForm();
        this.loadSchedules(rideId);
      },
      error: (error: unknown) => this.scheduleError.set(scheduleErrorMessage(error)),
    });
  }

  protected dayLabel(dayOfWeek: number | null): string {
    if (dayOfWeek === null) {
      return 'Todos los días';
    }

    return this.weekDays.find((day) => day.value === String(dayOfWeek))?.label ?? '';
  }

  protected formatTime(time: string): string {
    return time.slice(0, 5);
  }

  private loadSchedules(rideId: string): void {
    const requestId = ++this.schedulesRequestId;
    this.schedules.set([]);
    this.scheduleError.set(null);
    this.rideService.listSchedules(rideId).subscribe({
      next: (schedules) => {
        if (requestId === this.schedulesRequestId) {
          this.schedules.set(schedules);
        }
      },
      error: () => {
        if (requestId === this.schedulesRequestId) {
          this.scheduleError.set('No se pudieron cargar los horarios.');
        }
      },
    });
  }

  private resetScheduleForm(): void {
    this.editingScheduleId.set(null);
    this.scheduleForm.reset({
      dayOfWeek: 'daily',
      startTime: '10:00',
      endTime: '12:00',
      slotDurationMinutes: 30,
      slotCapacity: 20,
    });
  }

  private resetForm(): void {
    this.form.reset({ name: '', description: '', ticketPrice: 0, isActive: true });
  }

  protected changePage(page: number): void {
    if (page === this.page()) {
      return;
    }

    this.page.set(page);
    this.loadRides();
  }

  protected changePageSize(pageSize: number): void {
    if (pageSize === this.pageSize()) {
      return;
    }

    this.pageSize.set(pageSize);
    this.page.set(1);
    this.loadRides();
  }

  private loadRides(): void {
    this.ridesLoading.set(true);
    this.listError.set(null);
    this.rideService.list(this.page(), this.pageSize()).subscribe({
      next: (result) => {
        const resolvedPage = resolvePage(this.page(), this.pageSize(), result.totalCount);
        if (resolvedPage !== this.page()) {
          this.page.set(resolvedPage);
          this.loadRides();
          return;
        }

        this.rides.set(result.items);
        this.totalCount.set(result.totalCount);
        this.ridesLoading.set(false);
        this.listError.set(null);
      },
      error: () => {
        this.ridesLoading.set(false);
        this.listError.set('No se pudieron cargar las atracciones. Intenta nuevamente.');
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

function maxTwoDecimals(control: AbstractControl): ValidationErrors | null {
  const value = control.value as number;
  return Number.isFinite(value) && Number(value.toFixed(2)) === value ? null : { decimals: true };
}

function integer(control: AbstractControl): ValidationErrors | null {
  const value = Number(control.value);
  return Number.isInteger(value) ? null : { integer: true };
}

function scheduleWindowValidator(control: AbstractControl): ValidationErrors | null {
  const start = timeToMinutes(control.get('startTime')?.value as string);
  const end = timeToMinutes(control.get('endTime')?.value as string);
  const duration = Number(control.get('slotDurationMinutes')?.value);
  if (start === null || end === null || !Number.isFinite(duration) || duration <= 0) {
    return null;
  }

  if (end <= start) {
    return { windowOrder: true };
  }

  const windowMinutes = end - start;
  return windowMinutes >= duration && windowMinutes % duration === 0
    ? null
    : { windowAlignment: true };
}

function timeToMinutes(value: string): number | null {
  const [hours, minutes] = value.split(':').map(Number);
  return Number.isFinite(hours) && Number.isFinite(minutes) ? hours * 60 + minutes : null;
}

function scheduleErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    if (error.status === 403) {
      return 'No tienes permiso para modificar los horarios de esta atracción.';
    }

    if (error.status === 409) {
      return detail ?? 'El horario se superpone con otro existente.';
    }

    if (error.status === 400) {
      const problem = error.error as {
        detail?: string;
        errors?: Record<string, string[]>;
      } | null;
      const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
      return firstError ?? problem?.detail ?? 'Revisa los datos del horario.';
    }
  }

  return 'No se pudo guardar el horario. Intenta nuevamente.';
}

function rideErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'Ya existe una atracción con ese nombre.';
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

  return 'No se pudo guardar la atracción. Intenta nuevamente.';
}
