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
  protected readonly form = this.formBuilder.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    description: ['', [Validators.maxLength(500)]],
    ticketPrice: [0, [Validators.required, Validators.min(0.01)]],
    isActive: [true],
  });

  constructor() {
    this.loadRides();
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

    this.rideService.create(input).subscribe(() => {
      this.form.reset({ name: '', description: '', ticketPrice: 0, isActive: true });
      this.loadRides();
    });
  }

  private loadRides(): void {
    this.rideService.list().subscribe((rides) => this.rides.set(rides));
  }
}