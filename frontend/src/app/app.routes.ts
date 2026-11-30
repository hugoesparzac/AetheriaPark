import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { Login } from './features/login/login';
import { PortalShell } from './features/portal/portal-shell';

export const routes: Routes = [
  { path: 'login', component: Login },
  {
    path: 'portal',
    component: PortalShell,
    canActivate: [authGuard],
  },
  { path: '', pathMatch: 'full', redirectTo: 'portal' },
  { path: '**', redirectTo: 'portal' },
];
