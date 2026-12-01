import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Ride, RideService } from './ride.service';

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
    this.rideService.list().subscribe((rides) => this.rides.set(rides));
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
  }
}