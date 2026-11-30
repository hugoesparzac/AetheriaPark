import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const session = authService.session();
  const isLoginRequest = request.url.includes('/api/auth/login');

  let outgoingRequest = request;
  if (session !== null) {
    if (authService.isAuthenticated()) {
      outgoingRequest = request.clone({
        setHeaders: { Authorization: `Bearer ${session.token}` },
      });
    } else {
      authService.signOut();
    }
  }

  return next(outgoingRequest).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && !isLoginRequest) {
        authService.signOut();
        void router.navigate(['/login']);
      }

      return throwError(() => error);
    })
  );
};
