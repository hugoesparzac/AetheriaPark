import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Ride, RideService } from '../rides/ride.service';
import { Employee, EmployeeService } from './employee.service';

@Component({
  selector: 'app-employee-directory',
  imports: [ReactiveFormsModule],
  templateUrl: './employee-directory.html',
  styleUrl: './employee-directory.css',
})
export class EmployeeDirectory {
  private readonly employeeService = inject(EmployeeService);
  private readonly rideService = inject(RideService);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly rides = signal<Ride[]>([]);
  protected readonly selectedRideIds = signal<string[]>([]);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly form = this.formBuilder.group({
    firstName: [''],
    lastName: [''],
    documentNumber: [''],
    email: [''],
    phone: [''],
    role: this.formBuilder.control<'Admin' | 'RideOperator'>('RideOperator'),
  });

  constructor() {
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

  private loadEmployees(): void {
    this.employeeService.list().subscribe({
      next: (employees) => this.employees.set(employees),
      error: () =>
        this.errorMessage.set('No se pudieron cargar los empleados. Intenta nuevamente.'),
    });
  }

  private loadRides(): void {
    this.rideService.list().subscribe({
      next: (rides) => this.rides.set(rides),
      error: () =>
        this.errorMessage.set('No se pudieron cargar las atracciones. Intenta nuevamente.'),
    });
  }
}
