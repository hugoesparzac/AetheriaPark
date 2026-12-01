import { HttpErrorResponse } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Ride, RideInput, RideService } from './ride.service';

@Component({
  selector: 'app-ride-catalog',
  imports: [DecimalPipe, ReactiveFormsModule],
  templateUrl: './ride-catalog.html',
  styleUrl: './ride-catalog.css',
})
export class RideCatalog {
  private readonly rideService = inject(RideService);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly rides = signal<Ride[]>([]);
  protected readonly editingId = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly form = this.formBuilder.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    description: ['', [Validators.maxLength(500)]],
    ticketPrice: [0, [Validators.required, Validators.min(0.01)]],
    isActive: [true],
  });

  constructor() {
    this.loadRides();
  }

  protected editRide(ride: Ride): void {
    this.editingId.set(ride.id);
    this.errorMessage.set(null);
    this.form.setValue({
      name: ride.name,
      description: ride.description ?? '',
      ticketPrice: ride.ticketPrice,
      isActive: ride.isActive,
    });
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
    this.errorMessage.set(null);
    this.resetForm();
  }

  protected deleteRide(ride: Ride): void {
    if (!window.confirm(`¿Eliminar la atracción "${ride.name}"?`)) {
      return;
    }

    this.errorMessage.set(null);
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
    const request =
      editingId === null
        ? this.rideService.create(input)
        : this.rideService.update(editingId, input);
    request.subscribe({
      next: () => {
        this.editingId.set(null);
        this.resetForm();
        this.loadRides();
      },
      error: (error: unknown) => this.errorMessage.set(rideErrorMessage(error)),
    });
  }

  private resetForm(): void {
    this.form.reset({ name: '', description: '', ticketPrice: 0, isActive: true });
  }

  private loadRides(): void {
    this.rideService.list().subscribe((rides) => this.rides.set(rides));
  }
}

function rideErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse && error.status === 409) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    return detail ?? 'Ya existe una atracción con ese nombre.';
  }

  return 'No se pudo guardar la atracción. Intenta nuevamente.';
}
