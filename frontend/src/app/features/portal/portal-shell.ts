import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet, Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

interface NavigationItem {
  path: string;
  label: string;
}

@Component({
  selector: 'app-portal-shell',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './portal-shell.html',
  styleUrl: './portal-shell.css',
})
export class PortalShell {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly session = this.authService.session;
  protected readonly menuOpen = signal(false);
  protected readonly roleLabel = computed(() => {
    const role = this.session()?.role;
    return role === 'Admin' ? 'Administrador' : 'Operador de atracciones';
  });
  protected readonly navigation = computed<NavigationItem[]>(() => {
    if (this.session()?.role === 'Admin') {
      return [
        { path: '/portal/overview', label: 'Resumen' },
        { path: '/portal/employees', label: 'Empleados' },
        { path: '/portal/users', label: 'Usuarios' },
        { path: '/portal/rides', label: 'Atracciones' },
        { path: '/portal/buyers', label: 'Compradores' },
        { path: '/portal/sales', label: 'Ventas' },
        { path: '/portal/reports', label: 'Reportes' },
      ];
    }

    return [
      { path: '/portal/overview', label: 'Resumen' },
      { path: '/portal/rides', label: 'Mis atracciones' },
      { path: '/portal/buyers', label: 'Compradores' },
      { path: '/portal/sales', label: 'Ventas' },
      { path: '/portal/check-in', label: 'Check-in' },
    ];
  });

  protected toggleMenu(): void {
    this.menuOpen.update((open) => !open);
  }

  protected closeMenu(): void {
    this.menuOpen.set(false);
  }

  protected signOut(): void {
    this.closeMenu();
    this.authService.signOut();
    void this.router.navigate(['/login']);
  }
}
