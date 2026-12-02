import { Component, inject, signal } from '@angular/core';
import { User, UserService } from './user.service';

@Component({
  selector: 'app-user-directory',
  templateUrl: './user-directory.html',
  styleUrl: './user-directory.css',
})
export class UserDirectory {
  private readonly userService = inject(UserService);

  protected readonly users = signal<User[]>([]);
  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);

  constructor() {
    this.loadUsers();
  }

  protected roleLabel(role: User['role']): string {
    return role === 'Admin' ? 'Administrador' : 'Operador de atracciones';
  }

  protected lastLoginLabel(user: User): string {
    return user.lastLoginAt === null ? 'Sin ingresos' : formatLastLogin(user.lastLoginAt);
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
