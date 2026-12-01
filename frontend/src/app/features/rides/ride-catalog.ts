import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { Ride, RideService } from './ride.service';

@Component({
  selector: 'app-ride-catalog',
  imports: [DecimalPipe],
  templateUrl: './ride-catalog.html',
  styleUrl: './ride-catalog.css',
})
export class RideCatalog {
  private readonly rideService = inject(RideService);

  protected readonly rides = signal<Ride[]>([]);

  constructor() {
    this.rideService.list().subscribe((rides) => this.rides.set(rides));
  }
}