import { Component, inject, signal } from '@angular/core';
import { Employee, EmployeeService } from './employee.service';

@Component({
  selector: 'app-employee-directory',
  templateUrl: './employee-directory.html',
  styleUrl: './employee-directory.css',
})
export class EmployeeDirectory {
  private readonly employeeService = inject(EmployeeService);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly errorMessage = signal<string | null>(null);

  constructor() {
    this.loadEmployees();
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

  private loadEmployees(): void {
    this.employeeService.list().subscribe({
      next: (employees) => this.employees.set(employees),
      error: () =>
        this.errorMessage.set('No se pudieron cargar los empleados. Intenta nuevamente.'),
    });
  }
}
