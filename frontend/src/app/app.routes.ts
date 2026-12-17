import { Routes } from '@angular/router';
import { adminGuard } from './core/auth/admin.guard';
import { authGuard } from './core/auth/auth.guard';
import { guestGuard } from './core/auth/guest.guard';
import { rideOperatorGuard } from './core/auth/ride-operator.guard';
import { BuyerDirectory } from './features/buyers/buyer-directory';
import { EmployeeDirectory } from './features/employees/employee-directory';
import { Login } from './features/login/login';
import { PortalPlaceholder } from './features/portal/portal-placeholder';
import { PortalShell } from './features/portal/portal-shell';
import { RideCatalog } from './features/rides/ride-catalog';
import { UserDirectory } from './features/users/user-directory';

export const routes: Routes = [
  { path: 'login', component: Login, canActivate: [guestGuard] },
  {
    path: 'portal',
    component: PortalShell,
    canActivate: [authGuard],
    canActivateChild: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'overview' },
      {
        path: 'overview',
        component: PortalPlaceholder,
        data: { title: 'Resumen' },
      },
      {
        path: 'employees',
        component: EmployeeDirectory,
        canActivate: [adminGuard],
        data: { title: 'Empleados' },
      },
      {
        path: 'users',
        component: UserDirectory,
        canActivate: [adminGuard],
        data: { title: 'Usuarios' },
      },
      {
        path: 'rides',
        component: RideCatalog,
        data: { title: 'Atracciones' },
      },
      {
        path: 'buyers',
        component: BuyerDirectory,
        canActivate: [adminGuard],
        data: { title: 'Compradores' },
      },
      {
        path: 'sales',
        loadComponent: () =>
          import('./features/sales/sales-workspace').then((module) => module.SalesWorkspace),
        canActivate: [rideOperatorGuard],
        data: { title: 'Ventas' },
      },
      {
        path: 'reports',
        loadComponent: () =>
          import('./features/reports/reports-workspace').then((module) => module.ReportsWorkspace),
        canActivate: [adminGuard],
        data: { title: 'Reportes' },
      },
      {
        path: 'check-in',
        loadComponent: () =>
          import('./features/check-in/check-in-workspace').then(
            (module) => module.CheckInWorkspace
          ),
        canActivate: [rideOperatorGuard],
        data: { title: 'Check-in' },
      },
    ],
  },
  { path: '', pathMatch: 'full', redirectTo: 'portal' },
  { path: '**', redirectTo: 'portal' },
];
